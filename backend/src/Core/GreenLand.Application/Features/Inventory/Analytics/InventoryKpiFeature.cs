using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Analytics;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>
/// One KPI, carried with enough context to be read honestly (spec §30).
///
/// The value is nullable and the numerator/denominator are exposed alongside it, because a ratio
/// shown without its basis invites the wrong conclusion: 100% availability across two items is not
/// the same fact as 100% across two thousand, and a dash is more truthful than a zero when nothing
/// was measured.
/// </summary>
public sealed record InventoryKpiDto(
    string Key,
    decimal? Value,
    string Unit,
    decimal? Numerator,
    decimal? Denominator,
    /// <summary>True when higher is better; drives which direction the UI colours.</summary>
    bool HigherIsBetter);

public sealed record ExpiryWriteOffDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal QuantityWrittenOff,
    decimal? EstimatedValue);

public sealed record SlowMovingItemDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal QuantityOnHand,
    decimal QuantityIssuedInPeriod,
    /// <summary>Null when nothing was issued — the item has not turned over at all, which is the point.</summary>
    decimal? DaysOfStock);

public sealed record InventoryKpiReportDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    IReadOnlyList<InventoryKpiDto> Kpis,
    IReadOnlyList<ExpiryWriteOffDto> TopExpiryWriteOffs,
    IReadOnlyList<SlowMovingItemDto> SlowMovingItems);

// ---- Query -----------------------------------------------------------------------------------

public sealed record GetInventoryKpisQuery(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? WarehouseId = null,
    int TopCount = 10) : IQuery<Result<InventoryKpiReportDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:analytics:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

/// <summary>
/// The KPIs that judge how well inventory is being run, rather than describing what moved (spec §30).
///
/// The existing dashboard answers "what happened" — volumes, top items, movement by warehouse. These
/// answer "how well": is stock turning over or sitting, how much is expiring unused, how often does a
/// ward find an empty shelf, how much cash is tied up.
///
/// <b>Every ratio is nullable and ships with its numerator and denominator.</b> A percentage without
/// its basis is a trap: 100% availability across two items reads identically to 100% across two
/// thousand. Where nothing was measured the value is null, not zero — the two mean opposite things
/// and only one of them is an achievement.
///
/// Valuation uses the most recent recorded receipt cost per item, the same basis as the ABC analysis
/// (spec §25). Items never received at a recorded cost contribute nothing rather than a guessed price;
/// inventing one would put a fabricated number on a finance-facing figure.
/// </summary>
public sealed class GetInventoryKpisQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInventoryKpisQuery, Result<InventoryKpiReportDto>>
{
    public async Task<Result<InventoryKpiReportDto>> Handle(
        GetInventoryKpisQuery request, CancellationToken cancellationToken)
    {
        if (request.PeriodEnd < request.PeriodStart)
            return Result.Failure<InventoryKpiReportDto>(Error.Validation("Kpi.InvalidPeriod", "The period ends before it starts."));

        var from = new DateTimeOffset(request.PeriodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var to = new DateTimeOffset(request.PeriodEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
        var periodDays = Math.Max(1, request.PeriodEnd.DayNumber - request.PeriodStart.DayNumber + 1);

        // The period is applied in the database, and so are the sums: one row per item for what was
        // issued, one per item for what was disposed of (and how much of that was expiry), one per
        // item for what is on hand. This is the first screen most people open, and it used to read
        // the entire InventoryTransactions table -- the hospital's whole ledger, every call -- then
        // later the whole period, and fold either here.
        var transactionsQuery = dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.CreatedAt >= from && t.CreatedAt <= to)
            .InFacility(dbContext, request.FacilityId, t => t.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            transactionsQuery = transactionsQuery.Where(t => t.WarehouseId == warehouseId);

        var issuedByItem = await transactionsQuery
            .Where(t => t.Type == InventoryTransactionType.Issue)
            .GroupBy(t => t.ItemId)
            .Select(g => new { ItemId = g.Key, Quantity = g.Sum(t => t.Quantity) })
            .ToDictionaryAsync(x => x.ItemId, x => x.Quantity, cancellationToken);

        var disposedByItem = await transactionsQuery
            .Where(t => t.Type == InventoryTransactionType.DisposalOut)
            .GroupBy(t => t.ItemId)
            .Select(g => new
            {
                ItemId = g.Key,
                Quantity = g.Sum(t => t.Quantity),
                // Expiry is a reason code convention, matched without regard to case.
                Expired = g.Sum(t => t.ReasonCode != null && t.ReasonCode.ToUpper().Contains("EXPIRED") ? t.Quantity : 0m),
            })
            .ToListAsync(cancellationToken);

        var balancesQuery = dbContext.StockBalances.AsNoTracking()
            .Where(b => b.QuantityOnHand > 0)
            .InFacility(dbContext, request.FacilityId, b => b.WarehouseId);

        if (request.WarehouseId is { } balanceWarehouseId)
            balancesQuery = balancesQuery.Where(b => b.WarehouseId == balanceWarehouseId);

        var onHandByItem = await balancesQuery
            .GroupBy(b => b.ItemId)
            .Select(g => new { ItemId = g.Key, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToDictionaryAsync(x => x.ItemId, x => x.Quantity, cancellationToken);

        var unusableQuantity = await balancesQuery
            .Where(b => b.StockStatus != StockStatus.Available)
            .SumAsync(b => b.QuantityOnHand, cancellationToken);

        var itemIds = onHandByItem.Keys
            .Concat(issuedByItem.Keys)
            .Concat(disposedByItem.Select(d => d.ItemId))
            .Distinct()
            .ToList();

        var costByItem = await BuildCostLookupAsync(dbContext, itemIds, cancellationToken);

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        // ---- Consumption and holdings ----

        var consumptionValue = issuedByItem.Sum(kv => kv.Value * costByItem.GetValueOrDefault(kv.Key, 0m));
        var holdingValue = onHandByItem.Sum(kv => kv.Value * costByItem.GetValueOrDefault(kv.Key, 0m));

        // ---- Availability: how often is stock actually there when wanted ----

        var itemsWithMinimum = await dbContext.Items.AsNoTracking()
            .Where(i => i.IsActive && i.MinQuantity != null)
            .Select(i => new { i.Id, MinQuantity = i.MinQuantity!.Value })
            .ToListAsync(cancellationToken);

        var belowMinimum = itemsWithMinimum
            .Count(i => onHandByItem.GetValueOrDefault(i.Id) <= i.MinQuantity);

        // ---- Loss: what left the shelf without reaching a patient ----

        var disposedQuantity = disposedByItem.Sum(d => d.Quantity);
        var expiredQuantity = disposedByItem.Sum(d => d.Expired);
        var issuedQuantity = issuedByItem.Values.Sum();

        // ---- Non-available stock: present but not usable ----

        var totalOnHand = onHandByItem.Values.Sum();

        var kpis = new List<InventoryKpiDto>
        {
            // Turnover: consumption value over average holding value. The classic measure of whether
            // stock is working or sitting.
            Ratio("inventoryTurnover", consumptionValue, holdingValue, "x", higherIsBetter: true,
                scale: 1m, annualiseOver: periodDays),

            // Days of stock: how long current holdings would last at the observed rate. The inverse
            // question, and the one a storekeeper actually asks.
            DaysOfStock(holdingValue, consumptionValue, periodDays),

            Ratio("stockAvailability",
                itemsWithMinimum.Count - belowMinimum, itemsWithMinimum.Count, "%", higherIsBetter: true),

            Ratio("expiryWriteOffRate", expiredQuantity, issuedQuantity + disposedQuantity, "%",
                higherIsBetter: false),

            Ratio("disposalRate", disposedQuantity, issuedQuantity + disposedQuantity, "%",
                higherIsBetter: false),

            Ratio("unusableStockShare", unusableQuantity, totalOnHand, "%", higherIsBetter: false),

            new("stockValue", holdingValue > 0 ? Math.Round(holdingValue, 2) : null,
                "value", holdingValue, null, HigherIsBetter: false),
        };

        // ---- Where the loss is concentrated ----

        var writeOffsByItem = disposedByItem
            .OrderByDescending(x => x.Quantity * costByItem.GetValueOrDefault(x.ItemId, 0m))
            .ThenByDescending(x => x.Quantity)
            .Take(Math.Max(1, request.TopCount))
            .ToList();

        var topWriteOffs = writeOffsByItem
            .Where(x => items.ContainsKey(x.ItemId))
            .Select(x =>
            {
                var item = items[x.ItemId];
                var unitCost = costByItem.GetValueOrDefault(x.ItemId, 0m);

                return new ExpiryWriteOffDto(
                    x.ItemId, item.Code, item.Name, item.ArabicName, x.Quantity,
                    unitCost > 0 ? Math.Round(x.Quantity * unitCost, 2) : null);
            })
            .ToList();

        // ---- Stock that is not moving ----

        var dailyRate = (decimal)periodDays;

        var slowMoving = onHandByItem
            .Where(kv => kv.Value > 0 && items.ContainsKey(kv.Key))
            .Select(kv =>
            {
                var issued = issuedByItem.GetValueOrDefault(kv.Key);
                var item = items[kv.Key];

                // Null rather than infinity when nothing moved: an item that has not turned over at
                // all is the finding, and a made-up large number would sort alongside real figures.
                var daysOfStock = issued > 0
                    ? Math.Round(kv.Value / (issued / dailyRate), 1)
                    : (decimal?)null;

                return new SlowMovingItemDto(
                    kv.Key, item.Code, item.Name, item.ArabicName, kv.Value, issued, daysOfStock);
            })
            // Never-issued items first — they are the worst case — then the longest cover.
            .OrderBy(x => x.DaysOfStock is null ? 0 : 1)
            .ThenByDescending(x => x.DaysOfStock ?? 0m)
            .Take(Math.Max(1, request.TopCount))
            .ToList();

        return Result.Success(new InventoryKpiReportDto(
            request.PeriodStart, request.PeriodEnd, kpis, topWriteOffs, slowMoving));
    }

    /// <summary>
    /// A ratio with its basis attached. Returns a null value on an empty denominator rather than
    /// zero — "nothing measured" and "measured zero" are different facts.
    /// </summary>
    private static InventoryKpiDto Ratio(
        string key,
        decimal numerator,
        decimal denominator,
        string unit,
        bool higherIsBetter,
        decimal scale = 100m,
        int? annualiseOver = null)
    {
        // Turnover with nothing consumed is unmeasured, not zero turns -- the same reasoning that
        // makes an empty denominator null. A rate needs something to have happened on both sides.
        if (denominator <= 0 || (annualiseOver is not null && numerator <= 0))
            return new InventoryKpiDto(key, null, unit, numerator, denominator, higherIsBetter);

        var value = numerator / denominator * scale;

        // Turnover is conventionally quoted per year; a quarterly figure compared against an annual
        // benchmark would look like a catastrophe.
        if (annualiseOver is { } days && days > 0)
            value = value * 365m / days;

        return new InventoryKpiDto(key, Math.Round(value, 2), unit, numerator, denominator, higherIsBetter);
    }

    /// <summary>
    /// How many days the current holding would last at the observed consumption rate. Null when
    /// nothing was consumed — the stock would last forever, which is not a number worth printing.
    /// </summary>
    private static InventoryKpiDto DaysOfStock(decimal holdingValue, decimal consumptionValue, int periodDays)
    {
        if (consumptionValue <= 0 || holdingValue <= 0)
            return new InventoryKpiDto("daysOfStock", null, "days", holdingValue, consumptionValue, false);

        var dailyConsumption = consumptionValue / periodDays;

        return new InventoryKpiDto(
            "daysOfStock", Math.Round(holdingValue / dailyConsumption, 1), "days",
            holdingValue, consumptionValue, HigherIsBetter: false);
    }

    /// <summary>
    /// Most recent recorded receipt cost per item — the same basis as the ABC analysis, so the two
    /// reports cannot disagree about what an item is worth. Receipt lines carry no CreatedAt, but
    /// their ids are time-ordered GUIDs, so ordering by id is ordering by time.
    /// </summary>
    private static async Task<Dictionary<Guid, decimal>> BuildCostLookupAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken)
    {
        if (itemIds.Count == 0)
            return [];

        // The "latest per item" is a correlated subquery: one row per item, not every priced line.
        var pricedLines = dbContext.GoodsReceiptLines.AsNoTracking().Where(l => l.UnitCost != null);

        return await pricedLines
            .Where(l => itemIds.Contains(l.ItemId))
            .Where(l => l.Id == pricedLines
                .Where(x => x.ItemId == l.ItemId)
                .OrderByDescending(x => x.Id)
                .Select(x => x.Id)
                .First())
            .Select(l => new { l.ItemId, UnitCost = l.UnitCost!.Value })
            .ToDictionaryAsync(l => l.ItemId, l => l.UnitCost, cancellationToken);
    }
}
