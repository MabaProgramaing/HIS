using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Quotations;
using GreenLand.Application.Features.Inventory.SupplierPerformance;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Procurement;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>What the scorecard says about a supplier, folded to the three figures a buyer weighs; null when unrated.</summary>
public sealed record SupplierHintDto(
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    decimal? OnTimeDeliveryPercent,
    decimal? FillRatePercent,
    decimal? QualityAcceptancePercent,
    decimal? OverallScore,
    string? Grade,
    int OrdersReceived,
    /// <summary>Catalogue rows this supplier keeps for the items asked about (lead time, last price, MOQ).</summary>
    IReadOnlyList<SupplierCatalogueHintDto> Catalogue);

public sealed record SupplierCatalogueHintDto(
    Guid ItemId,
    int? LeadTimeDays,
    decimal? LastPrice,
    string? Currency,
    DateOnly? LastPriceEffectiveDate,
    decimal? MinimumOrderQuantity,
    bool IsPreferred);

/// <summary>One supplier's column in the comparison: their quotation as a whole, with the scorecard beside it.</summary>
public sealed record QuoteSupplierColumnDto(
    Guid SupplierId,
    string SupplierName,
    Guid QuotationId,
    string QuotationNumber,
    string Currency,
    int? LeadTimeDays,
    bool IsExpired,
    bool IsStaleVersion,
    int PriorReceiptCount,
    decimal? OnTimeDeliveryPercent,
    decimal? FillRatePercent,
    string? Grade,
    /// <summary>What this supplier's quoted lines come to, for the lines they quoted.</summary>
    decimal QuotedTotal);

/// <summary>One cell: a supplier's offer for one RFQ line, judged against the row and against their own catalogue.</summary>
public sealed record QuoteCellDto(
    Guid SupplierId,
    Guid QuotationId,
    Guid QuotationLineId,
    decimal? UnitPrice,
    decimal? LineTotal,
    bool IsAvailable,
    string AwardState,
    /// <summary>The lowest available, unexpired, current-version price in the row.</summary>
    bool IsBestPrice,
    decimal? LastPrice,
    DateOnly? LastPriceEffectiveDate,
    /// <summary>Quoted price against the catalogue's last price, as a percentage; null without a last price.</summary>
    decimal? ChangeFromLastPricePercent,
    decimal? MinimumOrderQuantity,
    /// <summary>False when the RFQ line asks for less than the supplier's MOQ.</summary>
    bool MeetsMinimumOrder);

public sealed record QuoteRowDto(
    Guid RfqLineId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    decimal Quantity,
    /// <summary>The supplier the row would go to on price alone; null when nobody quoted it available.</summary>
    Guid? RecommendedSupplierId,
    IReadOnlyList<QuoteCellDto> Cells);

public sealed record QuoteComparisonDto(
    Guid RfqId,
    string RfqNumber,
    int RfqVersion,
    string RfqStatus,
    IReadOnlyList<QuoteSupplierColumnDto> Suppliers,
    IReadOnlyList<QuoteRowDto> Rows,
    /// <summary>True when the scorecard could not be read (the caller may not hold the permission); hints are then null, not zero.</summary>
    bool ScorecardUnavailable);

// ---- Supplier hints (wizard step 2) -----------------------------------------------------------

/// <summary>
/// Choosing suppliers for a set of items (HIS-068): every active supplier with the scorecard's last
/// six months folded to three figures and a grade, and what their catalogue says about the items
/// in hand -- lead time, last price, minimum order. Suppliers who list any of the items come first.
/// </summary>
public sealed record GetProcurementSupplierHintsQuery(IReadOnlyList<Guid> ItemIds)
    : IQuery<Result<IReadOnlyList<SupplierHintDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:suppliers:read";

    public const int ScorecardWindowDays = 180;
}

public sealed class GetProcurementSupplierHintsQueryValidator : AbstractValidator<GetProcurementSupplierHintsQuery>
{
    public GetProcurementSupplierHintsQueryValidator()
    {
        RuleFor(x => x.ItemIds).NotNull().Must(ids => ids.Count <= 200).WithMessage("At most 200 items at once.");
    }
}

public sealed class GetProcurementSupplierHintsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock, ISender sender)
    : IRequestHandler<GetProcurementSupplierHintsQuery, Result<IReadOnlyList<SupplierHintDto>>>
{
    public async Task<Result<IReadOnlyList<SupplierHintDto>>> Handle(GetProcurementSupplierHintsQuery request, CancellationToken cancellationToken)
    {
        var suppliers = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Code, s.Name })
            .ToListAsync(cancellationToken);

        var itemIds = request.ItemIds.Distinct().ToList();
        var catalogue = itemIds.Count == 0
            ? []
            : await dbContext.SupplierItems.AsNoTracking()
                .Where(c => itemIds.Contains(c.ItemId))
                .Select(c => new { c.SupplierId, c.ItemId, c.LeadTimeDays, c.LastPrice, c.Currency, c.LastPriceEffectiveDate, c.MinimumOrderQuantity, c.IsPreferred })
                .ToListAsync(cancellationToken);
        var catalogueBySupplier = catalogue.ToLookup(c => c.SupplierId);

        var scorecards = await ProcurementScorecards.ReadAsync(sender, clock.UtcNow, cancellationToken);

        var hints = suppliers
            .Select(s =>
            {
                var card = scorecards?.GetValueOrDefault(s.Id);
                return new SupplierHintDto(
                    s.Id, s.Code, s.Name,
                    card?.OnTimeDeliveryPercent, card?.FillRatePercent, card?.QualityAcceptancePercent, card?.OverallScore, card?.Grade,
                    card?.OrdersReceived ?? 0,
                    catalogueBySupplier[s.Id]
                        .Select(c => new SupplierCatalogueHintDto(c.ItemId, c.LeadTimeDays, c.LastPrice, c.Currency, c.LastPriceEffectiveDate, c.MinimumOrderQuantity, c.IsPreferred))
                        .ToList());
            })
            .OrderByDescending(h => h.Catalogue.Count)
            .ThenByDescending(h => h.OverallScore ?? -1)
            .ThenBy(h => h.SupplierName)
            .ToList();

        return Result.Success<IReadOnlyList<SupplierHintDto>>(hints);
    }
}

// ---- Quote comparison (wizard step 4) ---------------------------------------------------------

/// <summary>
/// The side-by-side comparison for one RFQ (HIS-068): the spec §6.4 grid enriched with what a buyer
/// compares against -- the catalogue's last price and minimum order per supplier and item, the
/// scorecard's on-time and fill rates per supplier, the best price in each row, and a recommended
/// supplier per row on price alone (available, unexpired, current version). One request; the grid
/// and the scorecard are read through their own queries so the rules stay in one place each.
/// </summary>
public sealed record GetQuoteComparisonQuery(Guid RfqId) : IQuery<Result<QuoteComparisonDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:quotations:read";
}

public sealed class GetQuoteComparisonQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock, ISender sender)
    : IRequestHandler<GetQuoteComparisonQuery, Result<QuoteComparisonDto>>
{
    public async Task<Result<QuoteComparisonDto>> Handle(GetQuoteComparisonQuery request, CancellationToken cancellationToken)
    {
        var grid = await sender.Send(new GetQuotationComparisonQuery(request.RfqId), cancellationToken);
        if (grid.IsFailure)
            return Result.Failure<QuoteComparisonDto>(grid.FirstError);

        var comparison = grid.Value;
        var offers = comparison.Rows.SelectMany(r => r.Offers).ToList();
        var supplierIds = offers.Select(o => o.SupplierId).Distinct().ToList();
        var itemIds = comparison.Rows.Select(r => r.ItemId).Distinct().ToList();

        var catalogue = await dbContext.SupplierItems.AsNoTracking()
            .Where(c => supplierIds.Contains(c.SupplierId) && itemIds.Contains(c.ItemId))
            .Select(c => new { c.SupplierId, c.ItemId, c.LastPrice, c.LastPriceEffectiveDate, c.MinimumOrderQuantity })
            .ToListAsync(cancellationToken);
        var catalogueByPair = catalogue.ToDictionary(c => (c.SupplierId, c.ItemId));

        var scorecards = await ProcurementScorecards.ReadAsync(sender, clock.UtcNow, cancellationToken);
        var scorecardUnavailable = scorecards is null;
        scorecards ??= new Dictionary<Guid, SupplierPeriodScorecardDto>();

        var rows = comparison.Rows.Select(row =>
        {
            var candidates = row.Offers
                .Where(o => o.IsAvailable && !o.IsExpired && !o.IsStaleVersion && o.UnitPrice is not null)
                .ToList();
            var best = candidates.Count == 0 ? null : candidates.MinBy(o => o.UnitPrice!.Value);

            var cells = row.Offers.Select(o =>
            {
                var entry = catalogueByPair.GetValueOrDefault((o.SupplierId, row.ItemId));
                var change = entry?.LastPrice is { } last && last > 0 && o.UnitPrice is { } price
                    ? Math.Round((price - last) / last * 100m, 1)
                    : (decimal?)null;
                return new QuoteCellDto(
                    o.SupplierId, o.QuotationId, o.QuotationLineId!.Value, o.UnitPrice, o.LineTotal, o.IsAvailable, o.AwardState,
                    best is not null && o.QuotationLineId == best.QuotationLineId,
                    entry?.LastPrice, entry?.LastPriceEffectiveDate, change, entry?.MinimumOrderQuantity,
                    entry?.MinimumOrderQuantity is not { } moq || row.Quantity >= moq);
            }).ToList();

            return new QuoteRowDto(row.RfqLineId, row.ItemId, row.ItemCode, row.ItemName, row.Quantity, best?.SupplierId, cells);
        }).ToList();

        var columns = offers
            .GroupBy(o => o.QuotationId)
            .Select(g =>
            {
                var first = g.First();
                var card = scorecards.GetValueOrDefault(first.SupplierId);
                return new QuoteSupplierColumnDto(
                    first.SupplierId, first.SupplierName, first.QuotationId, first.QuotationNumber, first.Currency,
                    first.LeadTimeDays, first.IsExpired, first.IsStaleVersion, first.PriorReceiptCount,
                    card?.OnTimeDeliveryPercent, card?.FillRatePercent, card?.Grade,
                    g.Where(o => o.IsAvailable).Sum(o => o.LineTotal ?? 0m));
            })
            .OrderBy(c => c.SupplierName)
            .ToList();

        return Result.Success(new QuoteComparisonDto(
            comparison.RequestForQuotationId, comparison.RfqNumber, comparison.RfqVersion, comparison.RfqStatus,
            columns, rows, scorecardUnavailable));
    }
}

/// <summary>The scorecard's last six months per supplier, or null when the caller may not read it.</summary>
internal static class ProcurementScorecards
{
    internal static async Task<Dictionary<Guid, SupplierPeriodScorecardDto>?> ReadAsync(ISender sender, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var report = await sender.Send(
            new GetSupplierScorecardsQuery(today.AddDays(-GetProcurementSupplierHintsQuery.ScorecardWindowDays), today),
            cancellationToken);

        return report.IsSuccess ? report.Value.Scorecards.ToDictionary(s => s.SupplierId) : null;
    }
}
