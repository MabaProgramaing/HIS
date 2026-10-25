using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.LandedCosts;

/// <summary>Takes a posted landed cost back (a charge keyed in error, a shipment re-costed): the checker side, like posting.
/// The reversing entry is dated <paramref name="ReversalDate"/>, today when omitted.</summary>
public sealed record ReverseLandedCostAllocationCommand(Guid Id, DateOnly? ReversalDate = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:landed-costs:post";
}

/// <summary>
/// The mirror of posting, against the stock as it stands now rather than as it stood then. Each batch's landed cost per
/// unit comes off its receipt line and FIFO layer; the running value loses the landed cost of the units still on the
/// shelf (never more than was capitalised); and the rest -- the part that already left with issued goods, whether when
/// the landed cost posted or since -- is credited back to consumption, since those issues carried it. Every charge's
/// accrual is debited back and every expense charge credited back. A charge whose third-party invoice is linked cannot
/// be reversed until that invoice is unlinked, cancelled or voided (it has cleared, or will clear, the accrual).
/// </summary>
public sealed class ReverseLandedCostAllocationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReverseLandedCostAllocationCommand, Result>
{
    public async Task<Result> Handle(ReverseLandedCostAllocationCommand request, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.LandedCostAllocations
            .Include(a => a.ReceiptLines)
            .Include(a => a.Charges)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (allocation is null)
            return Result.Failure(Error.NotFound("LandedCost.NotFound", $"Landed cost '{request.Id}' was not found."));

        if (allocation.Status != LandedCostAllocationStatus.Posted)
            return Result.Failure(Error.Conflict("LandedCost.InvalidTransition", $"Only a posted landed cost can be reversed; this one is {allocation.Status}."));

        if (allocation.Charges.FirstOrDefault(c => c.PurchaseInvoiceId is not null) is { } linked)
            return Result.Failure(Error.Conflict(
                "LandedCost.InvoiceLinked", $"Charge {linked.LineNumber} is linked to a supplier invoice; unlink, cancel or void that invoice first."));

        var today = request.ReversalDate ?? DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        if (today < allocation.AllocationDate)
            return Result.Failure(Error.Validation("LandedCost.ReversalBeforePosting", "A landed cost cannot be reversed on a date before it was allocated."));
        var period = (await dbContext.FiscalPeriods.AsNoTracking()
                .Where(p => p.StartDate <= today && p.EndDate >= today)
                .ToListAsync(cancellationToken))
            .FirstOrDefault(p => p.CanAcceptPostings);

        if (period is null)
            return Result.Failure(Error.Validation("LandedCost.PeriodClosed", $"No open fiscal period covers {today:yyyy-MM-dd}."));

        var currency = await dbContext.Currencies.AsNoTracking().Where(c => c.IsBaseCurrency).Select(c => c.Code).FirstOrDefaultAsync(cancellationToken);

        if (currency is null)
            return Result.Failure(Error.Validation("LandedCost.NoBaseCurrency", "No base currency is configured yet."));

        var accounts = new PostLandedCostAllocationCommandHandler.PostingAccounts(dbContext, cancellationToken);
        var rule = await dbContext.PostingRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Event == PostingRuleEvents.LandedCostPosted && r.IsActive, cancellationToken);

        var debits = new Dictionary<Guid, decimal>();
        var credits = new Dictionary<Guid, decimal>();

        // ---- release each charge's accrual; take back each expense charge -------------------------------
        foreach (var charge in allocation.Charges)
        {
            Guid? accrualAccountId = charge.Payee == LandedCostPayee.GoodsSupplier ? await accounts.GoodsReceivedNotInvoicedAsync() : rule?.CreditAccountId;

            if (accrualAccountId is null)
                return Result.Failure(Error.Validation("LandedCost.AccrualAccountNotConfigured", "The account this landed cost accrued its charges to is no longer configured."));

            Add(debits, accrualAccountId.Value, charge.CostAmount);

            if (charge.Treatment == LandedCostTreatment.Expense)
            {
                if ((charge.ExpenseAccountId ?? rule?.DebitAccountId) is not { } expenseAccountId)
                    return Result.Failure(Error.Validation("LandedCost.ExpenseAccountNotConfigured", "The expense account this landed cost charged is no longer configured."));

                Add(credits, expenseAccountId, charge.CostAmount);
            }
        }

        // ---- take the landed cost back out of each batch ---------------------------------------------------
        var receiptLineIds = allocation.ReceiptLines.Select(l => l.GoodsReceiptLineId).ToList();
        var receiptLines = await dbContext.GoodsReceiptLines.Where(l => receiptLineIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, cancellationToken);
        var costStates = new Dictionary<(Guid, Guid), ItemCostState>();
        var averageCapacity = new Dictionary<(Guid, Guid), decimal>();

        foreach (var line in allocation.ReceiptLines.OrderBy(l => l.ItemId).ThenBy(l => l.WarehouseId).ThenBy(l => l.Id))
        {
            if (line.AllocatedAmount <= 0)
                continue;

            var key = (line.ItemId, line.WarehouseId);
            await concurrencyLock.AcquireAsync(line.ItemId, line.WarehouseId, cancellationToken);

            if (!costStates.TryGetValue(key, out var state))
            {
                state = await dbContext.ItemCostStates.FirstOrDefaultAsync(c => c.ItemId == line.ItemId && c.WarehouseId == line.WarehouseId, cancellationToken);

                if (state is null)
                    return Result.Failure(Error.Validation("LandedCost.ItemNotCosted", $"Item '{line.ItemId}' has no cost record in its warehouse to take landed cost from."));

                costStates[key] = state;
                averageCapacity[key] = Math.Max(0m, state.QuantityOnHand);
            }

            var layer = await dbContext.InventoryCostLayers.FirstOrDefaultAsync(l => l.GoodsReceiptLineId == line.GoodsReceiptLineId, cancellationToken);
            var method = await InventoryFifoCosting.ResolveMethodAsync(dbContext, line.ItemId, line.WarehouseId, cancellationToken);

            decimal onHand;

            if (method == CostMethod.Fifo && layer is not null)
            {
                onHand = layer.QuantityRemaining;
            }
            else
            {
                onHand = Math.Min(line.Quantity, averageCapacity[key]);
                averageCapacity[key] -= onHand;
            }

            var perUnit = Math.Round(line.AllocatedAmount / line.Quantity, 6);
            var fromStock = Math.Min(line.CapitalizedAmount, Math.Min(state.TotalValue, Math.Round(perUnit * onHand, 4)));
            var fromConsumption = line.AllocatedAmount - fromStock;

            try
            {
                state.RemoveLandedCost(fromStock);
                layer?.RemoveLandedCost(Math.Min(perUnit, layer.UnitCost));
                receiptLines[line.GoodsReceiptLineId].RemoveLandedCost(Math.Min(perUnit, receiptLines[line.GoodsReceiptLineId].LandedCostPerUnit));
            }
            catch (ArgumentOutOfRangeException ex)
            {
                return Result.Failure(Error.Validation("LandedCost.CannotReverse", ex.Message));
            }

            var facilityId = await accounts.FacilityOfAsync(line.WarehouseId);

            if (fromStock > 0)
            {
                if (await accounts.InventoryAsync(InventoryPostingPurpose.InventoryAsset, facilityId) is not { } assetAccountId)
                    return Result.Failure(Error.Validation("LandedCost.InventoryAccountNotConfigured", "No Inventory Asset account is configured for Inventory postings yet."));

                Add(credits, assetAccountId, fromStock);
            }

            if (fromConsumption > 0)
            {
                if (await accounts.InventoryAsync(InventoryPostingPurpose.ConsumptionExpense, facilityId) is not { } consumptionAccountId)
                    return Result.Failure(Error.Validation("LandedCost.ConsumptionAccountNotConfigured", "No Consumption Expense account is configured for Inventory postings yet."));

                Add(credits, consumptionAccountId, fromConsumption);
            }
        }

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            period.Id, today, $"Reversal of landed cost {allocation.Number}", sourceType: "LandedCostAllocation", sourceId: allocation.Id);

        try
        {
            foreach (var (accountId, amount) in debits)
                journalEntry.AddLine(JournalEntryLine.Create(accountId, amount, 0m, currency, 1m, amount, 0m, $"Reversal of landed cost {allocation.Number}", companyId: allocation.CompanyId));

            foreach (var (accountId, amount) in credits)
                journalEntry.AddLine(JournalEntryLine.Create(accountId, 0m, amount, currency, 1m, 0m, amount, $"Reversal of landed cost {allocation.Number}", companyId: allocation.CompanyId));

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            allocation.MarkReversed(journalEntry.Id, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("LandedCost.InvalidTransition", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("LandedCost.Invalid", ex.Message));
        }

        await unitOfWork.Repository<JournalEntry>().AddAsync(journalEntry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private static void Add(Dictionary<Guid, decimal> sums, Guid accountId, decimal amount)
    {
        if (amount > 0)
            sums[accountId] = sums.GetValueOrDefault(accountId) + amount;
    }
}

// ---- Third-party invoice -----------------------------------------------------------------------------

/// <summary>
/// Links a Draft purchase invoice from a freight forwarder, customs broker or insurer to the posted landed cost whose
/// charges it bills (spec §131-132): its lines are repointed at the landed cost accrual, so posting it clears that
/// accrual instead of booking the charge twice. With no <paramref name="LandedCostAllocationId"/> the landed cost is found
/// automatically: the one posted landed cost with open third-party charges from the invoice's supplier adding up to the
/// invoice's pre-tax total.
/// </summary>
public sealed record LinkPurchaseInvoiceToLandedCostCommand(Guid PurchaseInvoiceId, Guid? LandedCostAllocationId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:write";
}

public sealed class LinkPurchaseInvoiceToLandedCostCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<LinkPurchaseInvoiceToLandedCostCommand, Result<Guid>>
{
    /// <summary>A charge and the invoice billing it may differ by rounding, not by more.</summary>
    private const decimal MatchTolerance = 0.01m;

    public async Task<Result<Guid>> Handle(LinkPurchaseInvoiceToLandedCostCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.PurchaseInvoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == request.PurchaseInvoiceId, cancellationToken);

        if (invoice is null)
            return Result.Failure<Guid>(Error.NotFound("PurchaseInvoice.NotFound", $"Purchase invoice '{request.PurchaseInvoiceId}' was not found."));

        if (invoice.LandedCostAllocationId is not null)
            return Result.Failure<Guid>(Error.Conflict("PurchaseInvoice.AlreadyLinkedToLandedCost", "This invoice is already linked to a landed cost."));

        LandedCostAllocation? allocation;

        // A charge matches an invoice in the currency it was billed in, so the invoice's own pre-tax total is the figure
        // to compare against -- a base-currency invoice and a charge recorded without a currency both read as the base currency.
        var baseCurrencyCode = await dbContext.Currencies.AsNoTracking()
            .Where(c => c.IsBaseCurrency).Select(c => c.Code).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
        var invoiceCurrency = invoice.CurrencyCode ?? baseCurrencyCode;

        if (request.LandedCostAllocationId is { } allocationId)
        {
            allocation = await dbContext.LandedCostAllocations.Include(a => a.Charges).FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken);

            if (allocation is null)
                return Result.Failure<Guid>(Error.NotFound("LandedCost.NotFound", $"Landed cost '{allocationId}' was not found."));
        }
        else
        {
            var candidates = (await dbContext.LandedCostAllocations.Include(a => a.Charges)
                    .Where(a => a.Status == LandedCostAllocationStatus.Posted
                        && a.Charges.Any(c => c.Payee == LandedCostPayee.ThirdParty && c.SupplierId == invoice.SupplierId && c.PurchaseInvoiceId == null))
                    .ToListAsync(cancellationToken))
                .Where(a => Math.Abs(a.OpenThirdPartyCharges(invoice.SupplierId)
                    .Where(c => (c.CurrencyCode ?? baseCurrencyCode) == invoiceCurrency && c.ExchangeRate == invoice.ExchangeRate)
                    .Sum(c => c.DocumentAmount) - invoice.NetTotal) <= MatchTolerance)
                .ToList();

            if (candidates.Count != 1)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "PurchaseInvoice.LandedCostNotFound",
                    candidates.Count == 0
                        ? $"No posted landed cost has open charges from this supplier adding up to {invoice.NetTotal:N2} before tax; choose the landed cost to link."
                        : $"Several posted landed costs match ({string.Join(", ", candidates.Select(c => c.Number))}); choose the one this invoice bills."));
            }

            allocation = candidates[0];
        }

        var accrualAccountId = await dbContext.PostingRules.AsNoTracking()
            .Where(r => r.Event == PostingRuleEvents.LandedCostPosted && r.IsActive)
            .Select(r => r.CreditAccountId)
            .FirstOrDefaultAsync(cancellationToken);

        if (accrualAccountId is null)
            return Result.Failure<Guid>(Error.Validation(
                "PurchaseInvoice.LandedCostAccrualNotConfigured", $"No active '{PostingRuleEvents.LandedCostPosted}' posting rule names the accrual account."));

        try
        {
            allocation.LinkThirdPartyInvoice(invoice.SupplierId, invoice.Id, invoiceCurrency, baseCurrencyCode, invoice.ExchangeRate);
            invoice.LinkToLandedCost(allocation.Id, accrualAccountId.Value);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PurchaseInvoice.CannotLinkLandedCost", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(allocation.Id);
    }
}

/// <summary>A cancelled or voided third-party invoice no longer clears the landed cost accrual: its charges are open again.</summary>
internal static class LandedCostInvoiceLinks
{
    public static async Task ReleaseAsync(IApplicationDbContext dbContext, PurchaseInvoice invoice, CancellationToken cancellationToken)
    {
        if (invoice.LandedCostAllocationId is not { } allocationId)
            return;

        var allocation = await dbContext.LandedCostAllocations.Include(a => a.Charges).FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken);
        allocation?.UnlinkInvoice(invoice.Id);
    }
}
