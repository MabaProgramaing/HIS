using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Currencies;
using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.LandedCosts;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record LandedCostShareDto(Guid ChargeId, int ChargeLineNumber, decimal Amount);

/// <param name="CapitalizedAmount">How much of the allocation went into stock still on hand -- known only once
/// posted, since it depends on how much of the batch is left at that moment. Null on a draft.</param>
public sealed record LandedCostLineDto(
    Guid Id,
    Guid GoodsReceiptId,
    string GoodsReceiptNumber,
    Guid GoodsReceiptLineId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    decimal Quantity,
    decimal UnitCost,
    decimal ReceiptValue,
    decimal? WeightKg,
    decimal? VolumeCubicMetres,
    decimal? CustomFactor,
    decimal AllocatedAmount,
    decimal AllocatedPerUnit,
    decimal LandedUnitCost,
    decimal? CapitalizedAmount,
    decimal? ConsumedAmount,
    IReadOnlyList<LandedCostShareDto> Shares);

public sealed record LandedCostChargeDto(
    Guid Id,
    int LineNumber,
    LandedCostChargeType ChargeType,
    LandedCostTreatment Treatment,
    LandedCostAllocationBasis AllocationBasis,
    LandedCostPayee Payee,
    Guid? SupplierId,
    string? SupplierName,
    string? Reference,
    decimal Amount,
    Guid? TaxCodeId,
    string? TaxCode,
    decimal TaxRate,
    decimal TaxAmount,
    bool IsTaxRecoverable,
    decimal CostAmount,
    Guid? ExpenseAccountId,
    Guid? PurchaseInvoiceId = null,
    string? CurrencyCode = null,
    decimal DocumentAmount = 0m,
    decimal ExchangeRate = 1m);

public sealed record LandedCostAllocationDto(
    Guid Id,
    string Number,
    DateOnly AllocationDate,
    string? Description,
    LandedCostAllocationStatus Status,
    Guid? JournalEntryId,
    DateTimeOffset? PostedAt,
    decimal ChargeTotal,
    decimal TaxTotal,
    decimal CostTotal,
    decimal InventoryCostTotal,
    decimal ExpenseTotal,
    IReadOnlyList<LandedCostChargeDto> Charges,
    IReadOnlyList<LandedCostLineDto> Lines,
    Guid? CompanyId = null,
    Guid? ReversalJournalEntryId = null,
    DateTimeOffset? ReversedAt = null);

public sealed record LandedCostAllocationSummaryDto(
    Guid Id,
    string Number,
    DateOnly AllocationDate,
    string? Description,
    LandedCostAllocationStatus Status,
    IReadOnlyList<string> GoodsReceiptNumbers,
    int LineCount,
    int ChargeCount,
    decimal CostTotal,
    decimal InventoryCostTotal,
    decimal ExpenseTotal,
    DateTimeOffset? PostedAt);

public sealed record LandedCostReceiptLineCandidateDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal Quantity,
    decimal? UnitCost,
    decimal LandedCostPerUnit,
    string? LotNumber);

/// <summary>A goods receipt that landed cost can be allocated to, with its batches.</summary>
public sealed record LandedCostReceiptCandidateDto(
    Guid Id,
    string Number,
    DateTimeOffset ReceivedAt,
    string PurchaseOrderNumber,
    string SupplierName,
    string? SupplierArabicName,
    string WarehouseName,
    IReadOnlyList<LandedCostReceiptLineCandidateDto> Lines);

// ---- Inputs ----------------------------------------------------------------------------------------

/// <summary>A receipt batch to spread the charges over, with the shipped measures its bases need.</summary>
public sealed record LandedCostReceiptLineInput(
    Guid GoodsReceiptLineId,
    decimal? WeightKg = null,
    decimal? VolumeCubicMetres = null,
    decimal? CustomFactor = null);

public sealed record LandedCostChargeInput(
    LandedCostChargeType ChargeType,
    LandedCostTreatment Treatment,
    LandedCostAllocationBasis AllocationBasis,
    LandedCostPayee Payee,
    decimal Amount,
    Guid? SupplierId = null,
    string? Reference = null,
    Guid? TaxCodeId = null,
    bool IsTaxRecoverable = true,
    Guid? ExpenseAccountId = null,
    /// <summary>The currency the charge was billed in; null for the base currency.</summary>
    string? CurrencyCode = null,
    /// <summary>A rate typed in by hand; null looks up the latest recorded rate on the allocation date.</summary>
    decimal? ExchangeRate = null);

public interface ILandedCostDraft
{
    DateOnly AllocationDate { get; }

    string? Description { get; }

    IReadOnlyList<LandedCostReceiptLineInput> ReceiptLines { get; }

    IReadOnlyList<LandedCostChargeInput> Charges { get; }

    /// <summary>The group company the allocation belongs to; null in a single-company setup.</summary>
    Guid? CompanyId { get; }
}

public sealed class LandedCostDraftValidator : AbstractValidator<ILandedCostDraft>
{
    public LandedCostDraftValidator()
    {
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ReceiptLines).NotEmpty().WithMessage("A landed cost is allocated over at least one received line.");
        RuleFor(x => x.ReceiptLines.Count).LessThanOrEqualTo(500).When(x => x.ReceiptLines is not null);
        RuleFor(x => x.ReceiptLines).Must(l => l.Select(x => x.GoodsReceiptLineId).Distinct().Count() == l.Count)
            .When(x => x.ReceiptLines is not null).WithMessage("A receipt line appears once per landed cost.");
        RuleForEach(x => x.ReceiptLines).ChildRules(line =>
        {
            line.RuleFor(l => l.GoodsReceiptLineId).NotEmpty();
            line.RuleFor(l => l.WeightKg).GreaterThanOrEqualTo(0m).When(l => l.WeightKg is not null);
            line.RuleFor(l => l.VolumeCubicMetres).GreaterThanOrEqualTo(0m).When(l => l.VolumeCubicMetres is not null);
            line.RuleFor(l => l.CustomFactor).GreaterThanOrEqualTo(0m).When(l => l.CustomFactor is not null);
        });
        RuleFor(x => x.Charges).NotEmpty().WithMessage("A landed cost needs at least one charge.");
        RuleFor(x => x.Charges.Count).LessThanOrEqualTo(100).When(x => x.Charges is not null);
        RuleForEach(x => x.Charges).ChildRules(charge =>
        {
            charge.RuleFor(c => c.ChargeType).IsInEnum();
            charge.RuleFor(c => c.Treatment).IsInEnum();
            charge.RuleFor(c => c.AllocationBasis).IsInEnum();
            charge.RuleFor(c => c.Payee).IsInEnum();
            charge.RuleFor(c => c.Amount).GreaterThan(0m);
            charge.RuleFor(c => c.CurrencyCode).MaximumLength(3);
            charge.RuleFor(c => c.ExchangeRate).GreaterThan(0m).When(c => c.ExchangeRate is not null);
            charge.RuleFor(c => c.Reference).MaximumLength(64);
            charge.RuleFor(c => c.SupplierId).NotNull().When(c => c.Payee == LandedCostPayee.ThirdParty)
                .WithMessage("A charge billed by a third party must name that supplier.");
            charge.RuleFor(c => c.SupplierId).NotEqual(Guid.Empty).When(c => c.SupplierId is not null);
            charge.RuleFor(c => c.TaxCodeId).NotEqual(Guid.Empty).When(c => c.TaxCodeId is not null);
            charge.RuleFor(c => c.ExpenseAccountId).NotEqual(Guid.Empty).When(c => c.ExpenseAccountId is not null);
            charge.RuleFor(c => c.ExpenseAccountId).Null().When(c => c.Treatment == LandedCostTreatment.InventoryCost)
                .WithMessage("An inventory-cost charge is capitalised into stock, so it takes no expense account.");
        });
    }
}

/// <summary>
/// Builds an unsaved <see cref="LandedCostAllocation"/> from a request, validated against the receipts,
/// suppliers, tax codes and accounts it names -- shared by creating a draft and previewing one, so the
/// preview a user is shown is exactly what saving would produce.
/// </summary>
internal static class LandedCostDrafting
{
    public static async Task<Result<LandedCostAllocation>> BuildAsync(
        IApplicationDbContext dbContext, ILandedCostDraft request, Func<Guid, string> numberFactory, CancellationToken cancellationToken)
    {
        var lineIds = request.ReceiptLines.Select(l => l.GoodsReceiptLineId).ToList();

        var receiptLines = await dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => lineIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, cancellationToken);

        if (receiptLines.Count != lineIds.Count)
            return Result.Failure<LandedCostAllocation>(Error.Validation("LandedCost.ReceiptLineNotFound", "One or more receipt lines were not found."));

        var receiptIds = receiptLines.Values.Select(l => l.GoodsReceiptId).Distinct().ToList();

        var receipts = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => receiptIds.Contains(r.Id))
            .Select(r => new { r.Id, r.Number, r.Status, r.WarehouseId })
            .ToDictionaryAsync(r => r.Id, cancellationToken);

        if (receipts.Values.FirstOrDefault(r => r.Status == GoodsReceiptStatus.Voided) is { } voided)
            return Result.Failure<LandedCostAllocation>(Error.Validation(
                "LandedCost.ReceiptVoided", $"Goods receipt {voided.Number} has been voided; nothing is left to add cost to."));

        // A batch received without a price has no cost in the valuation for a landed cost to be added to --
        // allocating to it would put value into stock the books never costed.
        if (receiptLines.Values.FirstOrDefault(l => l.UnitCost is null) is { } uncosted)
            return Result.Failure<LandedCostAllocation>(Error.Validation(
                "LandedCost.ReceiptLineNotCosted",
                $"A batch on goods receipt {receipts[uncosted.GoodsReceiptId].Number} was received without a unit cost, so landed cost cannot be added to it."));

        var supplierIds = request.Charges.Select(c => c.SupplierId).OfType<Guid>().Distinct().ToList();
        var suppliers = await dbContext.BillingSuppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Code, s.IsActive })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        if (supplierIds.FirstOrDefault(id => !suppliers.TryGetValue(id, out var s) || !s.IsActive) is var badSupplier && badSupplier != Guid.Empty)
            return Result.Failure<LandedCostAllocation>(Error.Validation("LandedCost.InvalidSupplier", $"Supplier '{badSupplier}' was not found or is inactive."));

        var taxCodeIds = request.Charges.Select(c => c.TaxCodeId).OfType<Guid>().Distinct().ToList();
        var taxCodes = await dbContext.TaxCodes.AsNoTracking()
            .Where(t => taxCodeIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, cancellationToken);

        foreach (var taxCodeId in taxCodeIds)
        {
            if (!taxCodes.TryGetValue(taxCodeId, out var taxCode) || !taxCode.IsActive || !taxCode.IsEffectiveOn(request.AllocationDate))
                return Result.Failure<LandedCostAllocation>(Error.Validation(
                    "LandedCost.InvalidTaxCode", $"Tax code '{taxCodeId}' was not found, is inactive, or is not in effect on {request.AllocationDate:yyyy-MM-dd}."));
        }

        var accountIds = request.Charges.Select(c => c.ExpenseAccountId).OfType<Guid>().Distinct().ToList();
        var validAccounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => accountIds.Contains(a.Id) && a.IsPostingAccount && a.IsActive)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        if (accountIds.Except(validAccounts).FirstOrDefault() is var badAccount && badAccount != Guid.Empty)
            return Result.Failure<LandedCostAllocation>(Error.Validation(
                "LandedCost.InvalidAccount", $"Expense account '{badAccount}' must be an active posting account."));

        if (request.CompanyId is { } companyId
            && !await dbContext.Companies.AsNoTracking().AnyAsync(c => c.Id == companyId && c.IsActive, cancellationToken))
        {
            return Result.Failure<LandedCostAllocation>(Error.Validation("LandedCost.InvalidCompany", "The specified company does not exist or is deactivated."));
        }

        // Each charge is billed in its own currency and converted to the base currency here (spec §44-45), the same way
        // a purchase invoice is: the rate is the one typed in, else the latest recorded selling rate on the allocation
        // date. Before any base currency is configured a charge with no currency asked for stays unconverted.
        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var baseCurrencyConfigured = await dbContext.Currencies.AsNoTracking().AnyAsync(c => c.IsBaseCurrency, cancellationToken);
        var conversions = new Dictionary<(string?, decimal?), DocumentCurrencyContext>();
        var chargeCurrencies = new List<(DocumentCurrency? Currency, decimal BaseAmount)>();

        foreach (var charge in request.Charges)
        {
            if (!baseCurrencyConfigured && charge.CurrencyCode is null && charge.ExchangeRate is null)
            {
                chargeCurrencies.Add((null, charge.Amount));
                continue;
            }

            var key = (charge.CurrencyCode?.Trim().ToUpperInvariant(), charge.ExchangeRate);

            if (!conversions.TryGetValue(key, out var context))
            {
                var resolved = await DocumentCurrencies.ResolveAsync(
                    dbContext, charge.CurrencyCode, charge.ExchangeRate, request.AllocationDate, cancellationToken, ExchangeRateType.Selling);

                if (resolved.IsFailure)
                    return Result.Failure<LandedCostAllocation>(resolved.FirstError);

                context = resolved.Value;
                conversions[key] = context;
            }

            chargeCurrencies.Add((context.Currency, context.ToBase(charge.Amount)));
        }

        try
        {
            var allocation = LandedCostAllocation.Create(numberFactory, request.AllocationDate, request.Description);
            allocation.AssignCompany(request.CompanyId);

            foreach (var input in request.ReceiptLines)
            {
                var line = receiptLines[input.GoodsReceiptLineId];

                allocation.AddReceiptLine(
                    line.GoodsReceiptId, line.Id, line.ItemId, receipts[line.GoodsReceiptId].WarehouseId, line.Quantity,
                    line.UnitCost!.Value, input.WeightKg, input.VolumeCubicMetres, input.CustomFactor);
            }

            for (var i = 0; i < request.Charges.Count; i++)
            {
                var charge = request.Charges[i];
                var (currency, baseAmount) = chargeCurrencies[i];

                allocation.AddCharge(
                    charge.ChargeType, charge.Treatment, charge.AllocationBasis, charge.Payee, baseAmount, charge.SupplierId,
                    charge.Reference, charge.TaxCodeId, charge.TaxCodeId is { } id ? taxCodes[id].Rate : 0m, charge.IsTaxRecoverable,
                    charge.ExpenseAccountId, currency, charge.Amount, rounding.Tax);
            }

            // Refuse now rather than at posting: a draft whose charges cannot be allocated is not a draft
            // anyone can do anything with.
            allocation.ComputeShares(rounding.Line);

            return Result.Success(allocation);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<LandedCostAllocation>(Error.Validation("LandedCost.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<LandedCostAllocation>(Error.Validation("LandedCost.CannotAllocate", ex.Message));
        }
    }
}

internal static class LandedCostMapping
{
    public static async Task<LandedCostAllocationDto> ToDtoAsync(
        IApplicationDbContext dbContext, LandedCostAllocation allocation, CancellationToken cancellationToken)
    {
        var rounding = await RoundingRulesLoader.LoadAsync(dbContext, cancellationToken);
        var shares = allocation.ComputeShares(rounding.Line);
        var charges = allocation.Charges.OrderBy(c => c.LineNumber).ToList();
        var lineNumbers = charges.ToDictionary(c => c.Id, c => c.LineNumber);

        var receiptIds = allocation.ReceiptLines.Select(l => l.GoodsReceiptId).Distinct().ToList();
        var receiptNumbers = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => receiptIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.Number, cancellationToken);

        var itemIds = allocation.ReceiptLines.Select(l => l.ItemId).Distinct().ToList();
        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var supplierIds = charges.Select(c => c.SupplierId).OfType<Guid>().Distinct().ToList();
        var suppliers = await dbContext.BillingSuppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var taxCodeIds = charges.Select(c => c.TaxCodeId).OfType<Guid>().Distinct().ToList();
        var taxCodes = await dbContext.TaxCodes.AsNoTracking()
            .Where(t => taxCodeIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Code, cancellationToken);

        var isPosted = allocation.Status is LandedCostAllocationStatus.Posted or LandedCostAllocationStatus.Reversed;

        var lines = allocation.ReceiptLines
            .OrderBy(l => receiptNumbers.GetValueOrDefault(l.GoodsReceiptId)).ThenBy(l => items[l.ItemId].Code)
            .Select(l =>
            {
                var lineShares = shares.Where(s => s.ReceiptLineId == l.Id).ToList();
                var allocated = lineShares.Sum(s => s.Amount);
                var perUnit = Math.Round(allocated / l.Quantity, 6);

                return new LandedCostLineDto(
                    l.Id, l.GoodsReceiptId, receiptNumbers.GetValueOrDefault(l.GoodsReceiptId) ?? string.Empty, l.GoodsReceiptLineId,
                    l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, items[l.ItemId].ArabicName, l.WarehouseId,
                    l.Quantity, l.UnitCost, l.ReceiptValue, l.WeightKg, l.VolumeCubicMetres, l.CustomFactor,
                    allocated, perUnit, l.UnitCost + perUnit,
                    isPosted ? l.CapitalizedAmount : null,
                    isPosted ? l.ConsumedAmount : null,
                    lineShares.Select(s => new LandedCostShareDto(s.ChargeId, lineNumbers[s.ChargeId], s.Amount)).ToList());
            })
            .ToList();

        return new LandedCostAllocationDto(
            allocation.Id, allocation.Number, allocation.AllocationDate, allocation.Description, allocation.Status,
            allocation.JournalEntryId, allocation.PostedAt, allocation.ChargeTotal, allocation.TaxTotal, allocation.CostTotal,
            allocation.InventoryCostTotal, allocation.ExpenseTotal,
            charges.Select(c => new LandedCostChargeDto(
                c.Id, c.LineNumber, c.ChargeType, c.Treatment, c.AllocationBasis, c.Payee, c.SupplierId,
                c.SupplierId is { } s ? suppliers.GetValueOrDefault(s) : null, c.Reference, c.Amount, c.TaxCodeId,
                c.TaxCodeId is { } t ? taxCodes.GetValueOrDefault(t) : null, c.TaxRate, c.TaxAmount, c.IsTaxRecoverable,
                c.CostAmount, c.ExpenseAccountId, c.PurchaseInvoiceId, c.CurrencyCode, c.DocumentAmount, c.ExchangeRate)).ToList(),
            lines, allocation.CompanyId, allocation.ReversalJournalEntryId, allocation.ReversedAt);
    }
}

// ---- Create --------------------------------------------------------------------------------------

/// <summary>Records a Draft landed cost: the charges of a shipment and the receipt batches they are spread
/// over. Nothing changes in stock value or the ledger until it is posted.</summary>
public sealed record CreateLandedCostAllocationCommand(
    DateOnly AllocationDate,
    string? Description,
    IReadOnlyList<LandedCostReceiptLineInput> ReceiptLines,
    IReadOnlyList<LandedCostChargeInput> Charges,
    Guid? CompanyId = null) : ICommand<Result<Guid>>, IRequirePermission, ILandedCostDraft
{
    public string PermissionCode => "billing:landed-costs:write";
}

public sealed class CreateLandedCostAllocationCommandValidator : AbstractValidator<CreateLandedCostAllocationCommand>
{
    public CreateLandedCostAllocationCommandValidator() => Include(new LandedCostDraftValidator());
}

public sealed class CreateLandedCostAllocationCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateLandedCostAllocationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateLandedCostAllocationCommand request, CancellationToken cancellationToken)
    {
        var number = await documentNumberGenerator.GenerateAsync("LC", cancellationToken);

        var built = await LandedCostDrafting.BuildAsync(dbContext, request, _ => number, cancellationToken);

        if (built.IsFailure)
            return Result.Failure<Guid>(built.FirstError);

        await unitOfWork.Repository<LandedCostAllocation>().AddAsync(built.Value, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(built.Value.Id);
    }
}

// ---- Preview --------------------------------------------------------------------------------------

/// <summary>What a landed cost would do to each received line, without saving anything -- so the per-line
/// cost impact can be checked before the draft is even recorded.</summary>
public sealed record PreviewLandedCostAllocationQuery(
    DateOnly AllocationDate,
    string? Description,
    IReadOnlyList<LandedCostReceiptLineInput> ReceiptLines,
    IReadOnlyList<LandedCostChargeInput> Charges,
    Guid? CompanyId = null) : IQuery<Result<LandedCostAllocationDto>>, IRequirePermission, ILandedCostDraft
{
    public string PermissionCode => "billing:landed-costs:read";
}

public sealed class PreviewLandedCostAllocationQueryValidator : AbstractValidator<PreviewLandedCostAllocationQuery>
{
    public PreviewLandedCostAllocationQueryValidator() => Include(new LandedCostDraftValidator());
}

public sealed class PreviewLandedCostAllocationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PreviewLandedCostAllocationQuery, Result<LandedCostAllocationDto>>
{
    public async Task<Result<LandedCostAllocationDto>> Handle(PreviewLandedCostAllocationQuery request, CancellationToken cancellationToken)
    {
        var built = await LandedCostDrafting.BuildAsync(dbContext, request, _ => "PREVIEW", cancellationToken);

        if (built.IsFailure)
            return Result.Failure<LandedCostAllocationDto>(built.FirstError);

        return Result.Success(await LandedCostMapping.ToDtoAsync(dbContext, built.Value, cancellationToken));
    }
}

// ---- Cancel ----------------------------------------------------------------------------------------

public sealed record CancelLandedCostAllocationCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:landed-costs:write";
}

public sealed class CancelLandedCostAllocationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelLandedCostAllocationCommand, Result>
{
    public async Task<Result> Handle(CancelLandedCostAllocationCommand request, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.LandedCostAllocations.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (allocation is null)
            return Result.Failure(Error.NotFound("LandedCost.NotFound", $"Landed cost '{request.Id}' was not found."));

        try
        {
            allocation.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("LandedCost.InvalidTransition", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Queries -------------------------------------------------------------------------------------

public sealed record GetLandedCostAllocationQuery(Guid Id) : IQuery<Result<LandedCostAllocationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:landed-costs:read";
}

public sealed class GetLandedCostAllocationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetLandedCostAllocationQuery, Result<LandedCostAllocationDto>>
{
    public async Task<Result<LandedCostAllocationDto>> Handle(GetLandedCostAllocationQuery request, CancellationToken cancellationToken)
    {
        var allocation = await dbContext.LandedCostAllocations.AsNoTracking()
            .Include(a => a.ReceiptLines)
            .Include(a => a.Charges)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (allocation is null)
            return Result.Failure<LandedCostAllocationDto>(Error.NotFound("LandedCost.NotFound", $"Landed cost '{request.Id}' was not found."));

        return Result.Success(await LandedCostMapping.ToDtoAsync(dbContext, allocation, cancellationToken));
    }
}

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListLandedCostAllocationsQuery(LandedCostAllocationStatus? Status = null, Guid? GoodsReceiptId = null)
    : IQuery<Result<IReadOnlyList<LandedCostAllocationSummaryDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:landed-costs:read";

    public Guid? CompanyId { get; set; }
}

public sealed class ListLandedCostAllocationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLandedCostAllocationsQuery, Result<IReadOnlyList<LandedCostAllocationSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<LandedCostAllocationSummaryDto>>> Handle(
        ListLandedCostAllocationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LandedCostAllocations.AsNoTracking()
            .Include(a => a.ReceiptLines)
            .Include(a => a.Charges)
            .AsQueryable();

        if (request.Status is { } status)
            query = query.Where(a => a.Status == status);

        if (request.GoodsReceiptId is { } receiptId)
            query = query.Where(a => a.ReceiptLines.Any(l => l.GoodsReceiptId == receiptId));

        if (request.CompanyId is { } companyId)
            query = query.Where(a => a.CompanyId == companyId);

        var allocations = await query
            .OrderByDescending(a => a.AllocationDate).ThenByDescending(a => a.Number)
            .Take(500)
            .ToListAsync(cancellationToken);

        var receiptIds = allocations.SelectMany(a => a.ReceiptLines).Select(l => l.GoodsReceiptId).Distinct().ToList();
        var receiptNumbers = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => receiptIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, r => r.Number, cancellationToken);

        var dtos = allocations.Select(a => new LandedCostAllocationSummaryDto(
                a.Id, a.Number, a.AllocationDate, a.Description, a.Status,
                a.ReceiptLines.Select(l => receiptNumbers.GetValueOrDefault(l.GoodsReceiptId) ?? string.Empty).Distinct().Order().ToList(),
                a.ReceiptLines.Count, a.Charges.Count, a.CostTotal, a.InventoryCostTotal, a.ExpenseTotal, a.PostedAt))
            .ToList();

        return Result.Success<IReadOnlyList<LandedCostAllocationSummaryDto>>(dtos);
    }
}

/// <summary>Recent goods receipts landed cost can be allocated to -- not voided, and with at least one
/// batch received at a recorded price -- newest first, optionally narrowed by receipt or order number.</summary>
public sealed record ListLandedCostReceiptCandidatesQuery(string? Search = null)
    : IQuery<Result<IReadOnlyList<LandedCostReceiptCandidateDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:landed-costs:read";
}

public sealed class ListLandedCostReceiptCandidatesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLandedCostReceiptCandidatesQuery, Result<IReadOnlyList<LandedCostReceiptCandidateDto>>>
{
    public async Task<Result<IReadOnlyList<LandedCostReceiptCandidateDto>>> Handle(
        ListLandedCostReceiptCandidatesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.GoodsReceipts.AsNoTracking()
            .Include(r => r.Lines)
            .Where(r => r.Status != GoodsReceiptStatus.Voided && r.Lines.Any(l => l.UnitCost != null));

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToUpper();
            var orderIds = dbContext.PurchaseOrders.Where(p => p.Number.ToUpper().Contains(term)).Select(p => p.Id);
            query = query.Where(r => r.Number.ToUpper().Contains(term) || orderIds.Contains(r.PurchaseOrderId));
        }

        var receipts = await query.OrderByDescending(r => r.ReceivedAt).Take(50).ToListAsync(cancellationToken);

        var orderIdsFound = receipts.Select(r => r.PurchaseOrderId).Distinct().ToList();
        var orders = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => orderIdsFound.Contains(p.Id))
            .Select(p => new { p.Id, p.Number, p.SupplierId })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var supplierIds = orders.Values.Select(o => o.SupplierId).Distinct().ToList();
        var suppliers = await dbContext.Suppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Name, s.ArabicName })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var warehouseIds = receipts.Select(r => r.WarehouseId).Distinct().ToList();
        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

        var itemIds = receipts.SelectMany(r => r.Lines).Select(l => l.ItemId).Distinct().ToList();
        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var dtos = receipts.Select(r =>
            {
                var supplier = suppliers.GetValueOrDefault(orders[r.PurchaseOrderId].SupplierId);

                return new LandedCostReceiptCandidateDto(
                    r.Id, r.Number, r.ReceivedAt, orders[r.PurchaseOrderId].Number, supplier?.Name ?? string.Empty, supplier?.ArabicName,
                    warehouses.GetValueOrDefault(r.WarehouseId) ?? string.Empty,
                    r.Lines.OrderBy(l => items[l.ItemId].Code).Select(l => new LandedCostReceiptLineCandidateDto(
                        l.Id, l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, items[l.ItemId].ArabicName,
                        l.Quantity, l.UnitCost, l.LandedCostPerUnit, l.LotNumber)).ToList());
            })
            .ToList();

        return Result.Success<IReadOnlyList<LandedCostReceiptCandidateDto>>(dtos);
    }
}
