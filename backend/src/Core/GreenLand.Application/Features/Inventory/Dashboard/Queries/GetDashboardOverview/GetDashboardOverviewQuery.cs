using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Alerting;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetDashboardOverview;

// ---- Dashboard v2 overview (HIS-061) -----------------------------------------------------------
//
// "What needs me today", in one round trip. Each tile is a count with the route that shows the
// rows behind it; the alert feed is the caller's own inventory notifications. Three grouped reads
// -- stock, documents, alerts -- rather than one request per number, and never a row per balance.

/// <summary>One tile: what it counts, how many, and where the rows are.</summary>
/// <param name="Key">Stable identifier the page translates: stockOuts, belowMin, expiring, quarantined, openRecalls, overduePurchaseOrders, pendingReceipts.</param>
/// <param name="Route">App-relative route of the list that answers the tile.</param>
/// <param name="QueryParams">Filters the list should open with, when it supports them.</param>
public sealed record DashboardTileDto(string Key, int Count, string Route, IReadOnlyDictionary<string, string> QueryParams);

/// <summary>One of the caller's inventory alerts (HIS-041), newest first.</summary>
public sealed record DashboardAlertDto(Guid Id, string Title, string Body, string? DeepLink, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

public sealed record DashboardOverviewDto(
    IReadOnlyList<DashboardTileDto> Tiles,
    IReadOnlyList<DashboardAlertDto> Alerts,
    int ExpiringWithinDays,
    DateTimeOffset GeneratedAt);

/// <param name="WarehouseId">One warehouse, or every warehouse the caller may see.</param>
/// <param name="ExpiringWithinDays">The expiry tile's horizon.</param>
/// <param name="AlertLimit">How many of the newest alerts to return.</param>
public sealed record GetDashboardOverviewQuery(Guid? WarehouseId = null, int ExpiringWithinDays = 30, int AlertLimit = 20)
    : IQuery<Result<DashboardOverviewDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:dashboard:read";

    public Guid? FacilityId { get; set; }
}

public sealed class GetDashboardOverviewQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
    : IRequestHandler<GetDashboardOverviewQuery, Result<DashboardOverviewDto>>
{
    public async Task<Result<DashboardOverviewDto>> Handle(GetDashboardOverviewQuery request, CancellationToken cancellationToken)
    {
        if (request.ExpiringWithinDays is < 1 or > 365)
            return Result.Failure<DashboardOverviewDto>(Error.Validation("Dashboard.ExpiringWithinDays", "The expiry horizon must be between 1 and 365 days."));

        if (request.AlertLimit is < 1 or > 100)
            return Result.Failure<DashboardOverviewDto>(Error.Validation("Dashboard.AlertLimit", "The alert limit must be between 1 and 100."));

        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var warehousesQuery = dbContext.Warehouses.AsNoTracking()
            .Where(w => w.IsActive)
            .InFacility(dbContext, request.FacilityId, w => w.Id);

        if (request.WarehouseId is { } warehouseId)
            warehousesQuery = warehousesQuery.Where(w => w.Id == warehouseId);

        var warehouseIds = await warehousesQuery.Select(w => w.Id).ToListAsync(cancellationToken);

        // ---- Stock family: one grouped read of the balances, the arithmetic in memory ----------

        var stock = await DashboardOverviewReader.StockByItemAndStatusQuery(dbContext, warehouseIds).ToListAsync(cancellationToken);

        var minimums = await dbContext.Items.AsNoTracking()
            .Where(i => i.IsActive && i.MinQuantity != null && i.MinQuantity > 0)
            .Select(i => new { i.Id, MinQuantity = i.MinQuantity!.Value })
            .ToDictionaryAsync(i => i.Id, i => i.MinQuantity, cancellationToken);

        var availableByItem = stock
            .Where(s => s.StockStatus == StockStatus.Available)
            .ToDictionary(s => s.ItemId, s => s.Quantity);

        var stockOuts = minimums.Count(m => availableByItem.GetValueOrDefault(m.Key) <= 0m);
        var belowMin = minimums.Count(m => availableByItem.GetValueOrDefault(m.Key) is var onHand && onHand > 0m && onHand < m.Value);
        var quarantined = stock.Count(s => s.StockStatus == StockStatus.Quarantine && s.Quantity > 0m);

        var expiring = await DashboardOverviewReader.ExpiringLotsQuery(dbContext, warehouseIds, today.AddDays(request.ExpiringWithinDays))
            .CountAsync(cancellationToken);

        // ---- Document family -----------------------------------------------------------------

        var openRecalls = await dbContext.ProductRecalls.AsNoTracking()
            .CountAsync(r => r.Status == ProductRecallStatus.Active, cancellationToken);

        var overduePurchaseOrders = await DashboardOverviewReader.OverduePurchaseOrdersQuery(dbContext, warehouseIds, today)
            .CountAsync(cancellationToken);

        var pendingReceipts = await dbContext.AdvanceShippingNotices.AsNoTracking()
            .Where(a => a.Status == AdvanceShippingNoticeStatus.Announced && warehouseIds.Contains(a.WarehouseId))
            .CountAsync(cancellationToken);

        // ---- Alert feed: the caller's own inventory alerts, newest first ----------------------

        var alerts = currentUser.UserId is { } userId
            ? await dbContext.WorkflowNotifications.AsNoTracking()
                .Where(n => n.RecipientId == userId && n.Category == AlertEventToNotificationHandler.InventoryCategory)
                .OrderByDescending(n => n.CreatedAt)
                .Take(request.AlertLimit)
                .Select(n => new DashboardAlertDto(n.Id, n.Title, n.Body, n.DeepLink, n.CreatedAt, n.ReadAt))
                .ToListAsync(cancellationToken)
            : [];

        var warehouseParam = request.WarehouseId?.ToString();
        IReadOnlyDictionary<string, string> WithWarehouse(params (string Key, string Value)[] extra)
        {
            var dict = extra.ToDictionary(p => p.Key, p => p.Value);
            if (warehouseParam is not null)
                dict["warehouseId"] = warehouseParam;
            return dict;
        }

        var tiles = new List<DashboardTileDto>
        {
            new("stockOuts", stockOuts, "/inventory/warehouse-shortages", WithWarehouse(("severity", "stockOut"))),
            new("belowMin", belowMin, "/inventory/warehouse-shortages", WithWarehouse(("severity", "belowMin"))),
            new("expiring", expiring, "/inventory/expiring-stock", WithWarehouse(("days", request.ExpiringWithinDays.ToString()))),
            new("quarantined", quarantined, "/inventory/quarantine", WithWarehouse()),
            new("openRecalls", openRecalls, "/inventory/recalls", new Dictionary<string, string> { ["status"] = "Active" }),
            new("overduePurchaseOrders", overduePurchaseOrders, "/inventory/purchase-orders", WithWarehouse(("status", "Approved"), ("overdue", "true"))),
            new("pendingReceipts", pendingReceipts, "/inventory/asns", WithWarehouse(("status", "Announced"))),
        };

        return Result.Success(new DashboardOverviewDto(tiles, alerts, request.ExpiringWithinDays, now));
    }
}

/// <summary>The grouped reads behind the tiles, exposed so the shape tests can print their SQL.</summary>
public static class DashboardOverviewReader
{
    public sealed record StockRow(Guid ItemId, StockStatus StockStatus, decimal Quantity);

    /// <summary>On-hand per item and status across the warehouses: one GROUP BY, never a row per balance.</summary>
    public static IQueryable<StockRow> StockByItemAndStatusQuery(IApplicationDbContext dbContext, IReadOnlyList<Guid> warehouseIds) =>
        dbContext.StockBalances.AsNoTracking()
            .Where(b => warehouseIds.Contains(b.WarehouseId))
            .GroupBy(b => new { b.ItemId, b.StockStatus })
            .Select(g => new StockRow(g.Key.ItemId, g.Key.StockStatus, g.Sum(b => b.QuantityOnHand)));

    /// <summary>Lots with stock on the shelf that expire on or before the cutoff: grouped by lot so one lot in three bins counts once.</summary>
    public static IQueryable<Guid> ExpiringLotsQuery(IApplicationDbContext dbContext, IReadOnlyList<Guid> warehouseIds, DateOnly cutoff) =>
        dbContext.StockBalances.AsNoTracking()
            .Where(b => b.StockLotId != null && warehouseIds.Contains(b.WarehouseId) && b.QuantityOnHand > 0)
            .Join(dbContext.StockLots.AsNoTracking().Where(l => l.ExpiryDate != null && l.ExpiryDate <= cutoff),
                b => b.StockLotId, l => l.Id, (b, l) => l.Id)
            .Distinct();

    /// <summary>
    /// Open orders the supplier confirmed for a date that has passed. An unconfirmed order has no
    /// promise to be late against, so it is not counted -- a tile that guessed would cry wolf.
    /// </summary>
    public static IQueryable<Guid> OverduePurchaseOrdersQuery(IApplicationDbContext dbContext, IReadOnlyList<Guid> warehouseIds, DateOnly today) =>
        dbContext.PurchaseOrders.AsNoTracking()
            .Where(po => warehouseIds.Contains(po.WarehouseId)
                         && (po.Status == PurchaseOrderStatus.Approved || po.Status == PurchaseOrderStatus.PartiallyReceived)
                         && dbContext.SupplierConfirmations
                             .Where(c => c.PurchaseOrderId == po.Id)
                             .SelectMany(c => c.Lines)
                             .Any(l => l.ExpectedDeliveryDate != null && l.ExpectedDeliveryDate < today))
            .Select(po => po.Id);
}
