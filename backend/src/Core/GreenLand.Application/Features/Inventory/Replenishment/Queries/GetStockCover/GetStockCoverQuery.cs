using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;

/// <summary>How the days of cover compare with how long a delivery takes (HIS-052).</summary>
public enum StockCoverStatus
{
    /// <summary>No supplier lead time is known for the item, so cover cannot be judged against one.</summary>
    Unknown = 0,

    /// <summary>Cover is at least twice the lead time: an order placed now would land with room to spare.</summary>
    Covered = 1,

    /// <summary>Cover is between one and two lead times: order now, or the next delivery is a close call.</summary>
    Tight = 2,

    /// <summary>Cover is shorter than the lead time: stock runs out before an order placed today can arrive.</summary>
    Short = 3,
}

/// <param name="OnHand">Available stock at the warehouse.</param>
/// <param name="AverageDailyConsumption">Issues over the window, per day.</param>
/// <param name="CoverDays">On-hand divided by daily consumption; null when nothing was consumed in the window (nothing is running out).</param>
/// <param name="SupplierLeadTimeDays">Median days from order to receipt over the last 180 days; null when the item has not been received in that time.</param>
public sealed record StockCoverDto(
    Guid ItemId,
    Guid WarehouseId,
    decimal OnHand,
    decimal AverageDailyConsumption,
    decimal? CoverDays,
    int? SupplierLeadTimeDays,
    StockCoverStatus Status);

/// <summary>
/// Days of cover per item and warehouse: how long the shelf lasts at the recent rate of use, and
/// whether that is longer than the supplier takes to deliver (spec §46.3). Inventory computes it
/// because both inputs are Inventory's -- the ledger for consumption, the receipts for lead time;
/// the pharmacy shortage board reads the same figure through the stock gateway.
/// </summary>
/// <param name="WarehouseId">One warehouse, or every warehouse the caller may see.</param>
/// <param name="ItemIds">Restricts the answer to these items; null for every item with stock or consumption.</param>
/// <param name="WindowDays">How many days of issues the daily rate is averaged over.</param>
public sealed record GetStockCoverQuery(
    Guid? WarehouseId = null,
    IReadOnlyList<Guid>? ItemIds = null,
    int WindowDays = StockCoverReader.DefaultWindowDays)
    : IQuery<Result<IReadOnlyList<StockCoverDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:parlevels:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetStockCoverQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetStockCoverQuery, Result<IReadOnlyList<StockCoverDto>>>
{
    public async Task<Result<IReadOnlyList<StockCoverDto>>> Handle(GetStockCoverQuery request, CancellationToken cancellationToken)
    {
        if (request.WindowDays is < 1 or > 365)
            return Result.Failure<IReadOnlyList<StockCoverDto>>(Error.Validation("StockCover.WindowDays", "The window must be between 1 and 365 days."));

        var warehousesQuery = dbContext.Warehouses.AsNoTracking()
            .Where(w => w.IsActive)
            .InFacility(dbContext, request.FacilityId, w => w.Id);

        if (request.WarehouseId is { } warehouseId)
            warehousesQuery = warehousesQuery.Where(w => w.Id == warehouseId);

        var warehouseIds = await warehousesQuery.Select(w => w.Id).ToListAsync(cancellationToken);

        if (warehouseIds.Count == 0)
            return Result.Success<IReadOnlyList<StockCoverDto>>([]);

        var rows = await StockCoverReader.ReadAsync(dbContext, warehouseIds, request.ItemIds, request.WindowDays, clock.UtcNow, cancellationToken);

        return Result.Success(rows);
    }
}

/// <summary>The arithmetic, on its own so the pharmacy board and the tests use exactly this and nothing parallel.</summary>
public static class StockCoverMath
{
    /// <summary>On-hand over daily use; null when nothing was used -- stock that is not moving is not running out.</summary>
    public static decimal? CoverDays(decimal onHand, decimal averageDailyConsumption) =>
        averageDailyConsumption <= 0m ? null : Math.Round(Math.Max(onHand, 0m) / averageDailyConsumption, 1);

    /// <summary>
    /// The traffic light. Red when the shelf empties before an order placed today could arrive; amber
    /// when it would arrive with less than one more lead time to spare; green otherwise. No lead time,
    /// no judgement -- except that a shelf nobody draws from is not short of anything.
    /// </summary>
    public static StockCoverStatus Status(decimal? coverDays, int? supplierLeadTimeDays)
    {
        if (coverDays is null)
            return StockCoverStatus.Covered;

        if (supplierLeadTimeDays is not { } leadTime)
            return StockCoverStatus.Unknown;

        if (coverDays < leadTime)
            return StockCoverStatus.Short;

        return coverDays < 2 * leadTime ? StockCoverStatus.Tight : StockCoverStatus.Covered;
    }

    /// <summary>The middle value; the mean of the two middle values for an even count. Empty → null.</summary>
    public static int? Median(IReadOnlyList<int> values)
    {
        if (values.Count == 0)
            return null;

        var sorted = values.Order().ToList();
        var middle = sorted.Count / 2;

        return sorted.Count % 2 == 1
            ? sorted[middle]
            : (int)Math.Round((sorted[middle - 1] + sorted[middle]) / 2.0, MidpointRounding.AwayFromZero);
    }
}

/// <summary>
/// The three reads behind a cover figure, each one grouped query (HIS-036 style):
/// <list type="bullet">
///   <item>on-hand: Available balances summed per item and warehouse;</item>
///   <item>consumption: <c>Issue</c> ledger rows in the window summed per item and warehouse. Issues
///   are what the hospital used -- a transfer out is not consumption, a return is not negative
///   consumption -- and patient consumption (HIS-034) is already an Issue row on the ledger (the
///   consumption posting writes one with reason <c>PATIENT_CONSUMPTION_*</c>), so it is counted
///   once, here, and not added again;</item>
///   <item>lead time: days from the order (sent, or created if never marked sent) to each non-voided
///   receipt of the item in the last 180 days, per item, then the median. The date arithmetic is the
///   database's; the median is taken over the handful of receipts that come back.</item>
/// </list>
/// </summary>
public static class StockCoverReader
{
    public const int DefaultWindowDays = 30;

    /// <summary>How far back receipts are read for the lead time: long enough for a slow supplier to show more than one delivery.</summary>
    public const int LeadTimeWindowDays = 180;

    public static async Task<IReadOnlyList<StockCoverDto>> ReadAsync(
        IApplicationDbContext dbContext,
        IReadOnlyList<Guid> warehouseIds,
        IReadOnlyList<Guid>? itemIds,
        int windowDays,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (warehouseIds.Count == 0 || itemIds is { Count: 0 })
            return [];

        var since = now.AddDays(-windowDays);
        var leadTimeSince = now.AddDays(-LeadTimeWindowDays);

        var balances = dbContext.StockBalances.AsNoTracking()
            .Where(b => warehouseIds.Contains(b.WarehouseId) && b.StockStatus == StockStatus.Available);

        if (itemIds is not null)
            balances = balances.Where(b => itemIds.Contains(b.ItemId));

        var onHandByPair = await balances
            .GroupBy(b => new { b.ItemId, b.WarehouseId })
            .Select(g => new { g.Key.ItemId, g.Key.WarehouseId, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToDictionaryAsync(x => (x.ItemId, x.WarehouseId), x => x.Quantity, cancellationToken);

        var consumptionByPair = await ConsumptionQuery(dbContext, warehouseIds, itemIds, since)
            .ToDictionaryAsync(x => (x.ItemId, x.WarehouseId), x => x.Total, cancellationToken);

        var pairs = onHandByPair.Keys.Union(consumptionByPair.Keys).ToList();

        if (pairs.Count == 0)
            return [];

        var itemsInPlay = pairs.Select(p => p.Item1).Distinct().ToList();

        var leadTimeSamples = await LeadTimeQuery(dbContext, itemsInPlay, leadTimeSince).ToListAsync(cancellationToken);

        var leadTimeByItem = leadTimeSamples
            .GroupBy(s => s.ItemId)
            .ToDictionary(g => g.Key, g => StockCoverMath.Median(g.Select(s => s.Days).ToList()));

        return pairs
            .Select(pair =>
            {
                var onHand = onHandByPair.GetValueOrDefault(pair);
                var daily = Math.Round(consumptionByPair.GetValueOrDefault(pair) / windowDays, 4);
                var cover = StockCoverMath.CoverDays(onHand, daily);
                var leadTime = leadTimeByItem.GetValueOrDefault(pair.Item1);

                return new StockCoverDto(pair.Item1, pair.Item2, onHand, daily, cover, leadTime, StockCoverMath.Status(cover, leadTime));
            })
            .OrderBy(r => r.Status == StockCoverStatus.Short ? 0 : r.Status == StockCoverStatus.Tight ? 1 : 2)
            .ThenBy(r => r.CoverDays ?? decimal.MaxValue)
            .ToList();
    }

    /// <summary>Issues in the window, one row per item and warehouse. Public so the shape test can print it.</summary>
    public static IQueryable<ConsumptionRow> ConsumptionQuery(
        IApplicationDbContext dbContext, IReadOnlyList<Guid> warehouseIds, IReadOnlyList<Guid>? itemIds, DateTimeOffset since)
    {
        var issues = dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => warehouseIds.Contains(t.WarehouseId)
                        && t.Type == InventoryTransactionType.Issue
                        && t.CreatedAt >= since);

        if (itemIds is not null)
            issues = issues.Where(t => itemIds.Contains(t.ItemId));

        return issues
            .GroupBy(t => new { t.ItemId, t.WarehouseId })
            .Select(g => new ConsumptionRow(g.Key.ItemId, g.Key.WarehouseId, g.Sum(t => t.Quantity)));
    }

    /// <summary>One row per receipt line of the item in the window, with the order-to-receipt days computed by the database.</summary>
    public static IQueryable<LeadTimeSample> LeadTimeQuery(IApplicationDbContext dbContext, IReadOnlyList<Guid> itemIds, DateTimeOffset since)
    {
        var receipts = dbContext.GoodsReceipts.AsNoTracking()
            .Where(r => r.Status != GoodsReceiptStatus.Voided && r.ReceivedAt >= since);

        return dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => itemIds.Contains(l.ItemId))
            .Join(receipts, l => l.GoodsReceiptId, r => r.Id, (l, r) => new { l.ItemId, r.ReceivedAt, r.PurchaseOrderId })
            .Join(dbContext.PurchaseOrders.AsNoTracking(), x => x.PurchaseOrderId, o => o.Id,
                (x, o) => new LeadTimeSample(
                    x.ItemId,
                    DateOnly.FromDateTime(x.ReceivedAt.UtcDateTime).DayNumber
                    - DateOnly.FromDateTime((o.SentAt ?? o.CreatedAt).UtcDateTime).DayNumber));
    }

    public sealed record ConsumptionRow(Guid ItemId, Guid WarehouseId, decimal Total);

    public sealed record LeadTimeSample(Guid ItemId, int Days);
}
