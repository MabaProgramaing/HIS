using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PostingRules;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.LandedCosts;

/// <summary>Posts a Draft landed cost: capitalises its inventory-cost charges into the received batches'
/// cost and journals every charge. The checker side of maker-checker -- a separate right from drafting.</summary>
public sealed record PostLandedCostAllocationCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:landed-costs:post";
}

/// <summary>
/// Posting a landed cost changes three things in one transaction, and they must agree:
///
/// <b>Cost.</b> Each received batch's share is added per unit to its goods receipt line, to the FIFO cost
/// layer that batch created, and to the item's running value in its warehouse -- so whichever costing method
/// is in force, a later issue carries the landed price, not the supplier's.
///
/// <b>What is still on the shelf.</b> Only the part of a share belonging to units still in stock can raise
/// stock value; units already issued left at the old price, and their part of the charge is what those
/// issues should have cost, so it goes to consumption. Under FIFO "still in stock" is exactly what remains
/// of the batch's own layer. Under weighted average batches are blended, so the batch counts as on hand up
/// to whatever quantity the warehouse still carries for the item.
///
/// <b>Ledger.</b> Dr Inventory (and Dr Consumption for the issued part) for inventory-cost charges, Dr the
/// expense account for expense charges, Cr each charge's accrual -- Goods-Received-Not-Invoiced when the
/// goods supplier bills it, the <see cref="PostingRuleEvents.LandedCostPosted"/> accrual when a third party
/// does (see <see cref="LandedCostPayee"/> for why neither is Accounts Payable). Accounts come from the same
/// configuration everything else posts through: the Inventory posting map (per facility, central fallback)
/// and the posting rule.
/// </summary>
public sealed class PostLandedCostAllocationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PostLandedCostAllocationCommand, Result>
{
    public async Task<Result> Handle(PostLandedCostAllocationCommand request, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.LandedCostAllocations
            .Include(a => a.ReceiptLines)
            .Include(a => a.Charges)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (allocation is null)
            return Result.Failure(Error.NotFound("LandedCost.NotFound", $"Landed cost '{request.Id}' was not found."));

        if (allocation.Status != LandedCostAllocationStatus.Draft)
            return Result.Failure(Error.Conflict("LandedCost.InvalidTransition", $"Only a draft landed cost can be posted; this one is {allocation.Status}."));

        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        IReadOnlyDictionary<Guid, decimal> allocatedByLine;

        try
        {
            allocatedByLine = allocation.AllocatedByLine(rounding.Line);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("LandedCost.CannotAllocate", ex.Message));
        }

        var period = (await dbContext.FiscalPeriods.AsNoTracking()
                .Where(p => p.StartDate <= allocation.AllocationDate && p.EndDate >= allocation.AllocationDate)
                .ToListAsync(cancellationToken))
            .FirstOrDefault(p => p.CanAcceptPostings);

        if (period is null)
            return Result.Failure(Error.Validation(
                "LandedCost.PeriodClosed", $"No open fiscal period covers {allocation.AllocationDate:yyyy-MM-dd}."));

        var currency = await dbContext.Currencies.AsNoTracking()
            .Where(c => c.IsBaseCurrency)
            .Select(c => c.Code)
            .FirstOrDefaultAsync(cancellationToken);

        if (currency is null)
            return Result.Failure(Error.Validation("LandedCost.NoBaseCurrency", "No base currency is configured yet."));

        var receiptIds = allocation.ReceiptLines.Select(l => l.GoodsReceiptId).Distinct().ToList();
        var voided = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => receiptIds.Contains(r.Id) && r.Status == GoodsReceiptStatus.Voided)
            .Select(r => r.Number)
            .FirstOrDefaultAsync(cancellationToken);

        if (voided is not null)
            return Result.Failure(Error.Validation("LandedCost.ReceiptVoided", $"Goods receipt {voided} has been voided since this landed cost was drafted."));

        var accounts = new PostingAccounts(dbContext, cancellationToken);
        var rule = await dbContext.PostingRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Event == PostingRuleEvents.LandedCostPosted && r.IsActive, cancellationToken);

        var debits = new Dictionary<(Guid AccountId, string Description), decimal>();
        var credits = new Dictionary<(Guid AccountId, string Description), decimal>();

        // ---- the credit side: every charge accrued to whoever bills it --------------------------------
        foreach (var charge in allocation.Charges.OrderBy(c => c.LineNumber))
        {
            Guid? creditAccountId = charge.Payee == LandedCostPayee.GoodsSupplier
                ? await accounts.GoodsReceivedNotInvoicedAsync()
                : rule?.CreditAccountId;

            if (creditAccountId is null)
            {
                return Result.Failure(charge.Payee == LandedCostPayee.GoodsSupplier
                    ? Error.Validation("LandedCost.GrniAccountNotConfigured", "No Goods-Received-Not-Invoiced account is configured for Inventory postings yet.")
                    : PostingRuleResolver.NoAccountError("credit", PostingRuleEvents.LandedCostPosted));
            }

            Add(credits, creditAccountId.Value, Describe(allocation, charge), charge.CostAmount);

            if (charge.Treatment == LandedCostTreatment.Expense)
            {
                var expenseAccountId = charge.ExpenseAccountId ?? rule?.DebitAccountId;

                if (expenseAccountId is null)
                    return Result.Failure(PostingRuleResolver.NoAccountError("debit", PostingRuleEvents.LandedCostPosted));

                Add(debits, expenseAccountId.Value, Describe(allocation, charge), charge.CostAmount);
            }
        }

        // ---- the debit side for inventory cost: raise each batch's cost ---------------------------------
        var receiptLineIds = allocation.ReceiptLines.Select(l => l.GoodsReceiptLineId).ToList();
        var receiptLines = await dbContext.GoodsReceiptLines
            .Where(l => receiptLineIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, cancellationToken);

        var capitalizedByLine = new Dictionary<Guid, decimal>();
        var costStates = new Dictionary<(Guid ItemId, Guid WarehouseId), ItemCostState>();
        var averageCapacity = new Dictionary<(Guid ItemId, Guid WarehouseId), decimal>();
        var inventoryDescription = $"Landed cost {allocation.Number}: capitalised";
        var consumedDescription = $"Landed cost {allocation.Number}: on goods already issued";

        // Locks are taken in a stable order so two postings touching the same items cannot deadlock.
        foreach (var line in allocation.ReceiptLines.OrderBy(l => l.ItemId).ThenBy(l => l.WarehouseId).ThenBy(l => l.Id))
        {
            var share = allocatedByLine[line.Id];

            if (share <= 0)
                continue;

            var key = (line.ItemId, line.WarehouseId);

            await concurrencyLock.AcquireAsync(line.ItemId, line.WarehouseId, cancellationToken);

            if (!costStates.TryGetValue(key, out var state))
            {
                state = await dbContext.ItemCostStates
                    .FirstOrDefaultAsync(c => c.ItemId == line.ItemId && c.WarehouseId == line.WarehouseId, cancellationToken);

                if (state is null)
                    return Result.Failure(Error.Validation(
                        "LandedCost.ItemNotCosted", $"Item '{line.ItemId}' has no cost record in its warehouse to add landed cost to."));

                costStates[key] = state;
                averageCapacity[key] = Math.Max(0m, state.QuantityOnHand);
            }

            var layer = await dbContext.InventoryCostLayers
                .FirstOrDefaultAsync(l => l.GoodsReceiptLineId == line.GoodsReceiptLineId, cancellationToken);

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

            var capitalized = onHand >= line.Quantity ? share : Math.Round(share * onHand / line.Quantity, 4);
            var perUnit = Math.Round(share / line.Quantity, 6);

            state.Revalue(capitalized);
            layer?.AddLandedCost(perUnit);
            receiptLines[line.GoodsReceiptLineId].ApplyLandedCost(perUnit);
            capitalizedByLine[line.Id] = capitalized;

            var facilityId = await accounts.FacilityOfAsync(line.WarehouseId);

            if (capitalized > 0)
            {
                var assetAccountId = await accounts.InventoryAsync(InventoryPostingPurpose.InventoryAsset, facilityId);

                if (assetAccountId is null)
                    return Result.Failure(Error.Validation("LandedCost.InventoryAccountNotConfigured", "No Inventory Asset account is configured for Inventory postings yet."));

                Add(debits, assetAccountId.Value, inventoryDescription, capitalized);
            }

            if (share - capitalized > 0)
            {
                var consumptionAccountId = await accounts.InventoryAsync(InventoryPostingPurpose.ConsumptionExpense, facilityId);

                if (consumptionAccountId is null)
                    return Result.Failure(Error.Validation(
                        "LandedCost.ConsumptionAccountNotConfigured",
                        "Some of these goods have already been issued, and no Consumption Expense account is configured for Inventory postings to charge their share of the landed cost to."));

                Add(debits, consumptionAccountId.Value, consumedDescription, share - capitalized);
            }
        }

        var usedAccountIds = debits.Keys.Concat(credits.Keys).Select(k => k.AccountId).Distinct().ToList();
        var invalidAccount = await dbContext.Accounts.AsNoTracking()
            .Where(a => usedAccountIds.Contains(a.Id) && (!a.IsPostingAccount || !a.IsActive))
            .Select(a => a.Code)
            .FirstOrDefaultAsync(cancellationToken);

        if (invalidAccount is not null)
            return Result.Failure(Error.Validation("LandedCost.AccountInvalid", $"Account '{invalidAccount}' must be an active posting account."));

        var journalEntry = JournalEntry.Create(
            id => $"JE-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            period.Id,
            allocation.AllocationDate,
            $"Landed cost {allocation.Number}",
            sourceType: "LandedCostAllocation",
            sourceId: allocation.Id);

        try
        {
            foreach (var ((accountId, description), amount) in debits)
                journalEntry.AddLine(JournalEntryLine.Create(accountId, amount, 0m, currency, 1m, amount, 0m, description, companyId: allocation.CompanyId));

            foreach (var ((accountId, description), amount) in credits)
                journalEntry.AddLine(JournalEntryLine.Create(accountId, 0m, amount, currency, 1m, 0m, amount, description, companyId: allocation.CompanyId));

            // Expense charges hit expense accounts a budget may cover (spec §54); an entry built here never
            // passes through the pipeline's own check.
            if (await BudgetControlCheck.FindFirstViolationAsync(dbContext, journalEntry, cancellationToken) is { } budgetViolation)
                return Result.Failure(budgetViolation);

            journalEntry.SubmitForApproval();
            journalEntry.Approve();
            journalEntry.Post(dateTimeProvider.UtcNow);

            allocation.Post(journalEntry.Id, dateTimeProvider.UtcNow, capitalizedByLine, rounding.Line);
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

    private static void Add(Dictionary<(Guid, string), decimal> sums, Guid accountId, string description, decimal amount)
    {
        if (amount <= 0)
            return;

        sums[(accountId, description)] = sums.GetValueOrDefault((accountId, description)) + amount;
    }

    private static string Describe(LandedCostAllocation allocation, LandedCostCharge charge) =>
        $"Landed cost {allocation.Number}: {charge.ChargeType}{(charge.Reference is null ? string.Empty : $" {charge.Reference}")}";

    /// <summary>Account lookups memoised for one posting -- a shipment of fifty lines resolves the same few
    /// accounts fifty times otherwise.</summary>
    internal sealed class PostingAccounts(IApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        private readonly Dictionary<Guid, Guid?> _facilities = [];
        private readonly Dictionary<(InventoryPostingPurpose, Guid?), Guid?> _inventory = [];
        private Guid? _grni;
        private bool _grniResolved;

        public async Task<Guid?> FacilityOfAsync(Guid warehouseId)
        {
            if (!_facilities.TryGetValue(warehouseId, out var facilityId))
            {
                facilityId = await dbContext.Warehouses.AsNoTracking()
                    .Where(w => w.Id == warehouseId)
                    .Select(w => w.FacilityId)
                    .FirstOrDefaultAsync(cancellationToken);

                _facilities[warehouseId] = facilityId;
            }

            return facilityId;
        }

        /// <summary>A facility mapping wins over the central fallback -- the same rule the inventory-to-ledger
        /// bridge applies, so a landed cost lands in the same inventory account its receipt did.</summary>
        public async Task<Guid?> InventoryAsync(InventoryPostingPurpose purpose, Guid? facilityId)
        {
            if (_inventory.TryGetValue((purpose, facilityId), out var cached))
                return cached;

            var candidates = await dbContext.InventoryPostingAccountMaps.AsNoTracking()
                .Where(m => m.Purpose == purpose && m.IsActive && (m.FacilityId == facilityId || m.FacilityId == null))
                .Select(m => new { m.FacilityId, m.AccountId })
                .ToListAsync(cancellationToken);

            var accountId = (candidates.FirstOrDefault(m => m.FacilityId == facilityId) ?? candidates.FirstOrDefault(m => m.FacilityId == null))
                ?.AccountId;

            _inventory[(purpose, facilityId)] = accountId;
            return accountId;
        }

        /// <summary>The central GRNI account -- the one a purchase invoice linked to the receipt debits when it
        /// clears the accrual (see <c>LinkPurchaseInvoiceToGoodsReceiptCommandHandler</c>).</summary>
        public async Task<Guid?> GoodsReceivedNotInvoicedAsync()
        {
            if (!_grniResolved)
            {
                var accountId = await dbContext.InventoryPostingAccountMaps.AsNoTracking()
                    .Where(m => m.Purpose == InventoryPostingPurpose.GoodsReceivedNotInvoiced && m.IsActive && m.FacilityId == null)
                    .Select(m => m.AccountId)
                    .FirstOrDefaultAsync(cancellationToken);

                _grni = accountId == Guid.Empty ? null : accountId;
                _grniResolved = true;
            }

            return _grni;
        }
    }
}
