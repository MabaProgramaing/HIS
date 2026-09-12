using System.Collections.Concurrent;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetNavCounts;

/// <summary>
/// The numbers the sidebar badges show: how much is waiting in each queue a person might open.
///
/// Every field is a count of records in a "somebody has to act on this" state, and each one is
/// defined to match what the corresponding list shows with its default queue filter, so a badge of
/// 3 opens onto three rows. <see cref="LowStockScopes"/> and <see cref="ExpiringLots"/> come from the
/// stock-balance projection rather than the ledger, which is what makes them cheap enough to poll.
/// </summary>
public sealed record NavCountsDto(
    int RequisitionsPendingApproval,
    int DepartmentRequisitionsPending,
    int AsnsAnnounced,
    int ReceiptsAwaitingInspection,
    int PickListsOpen,
    int TransfersInTransit,
    int CycleCountsOpen,
    int RecallsActive,
    int LowStockScopes,
    int ExpiringLots,
    DateTimeOffset ComputedAt);

/// <summary>
/// Facility-scoped like the stock valuation report: a person restricted to one facility sees the
/// queues of that facility's warehouses. <see cref="ExpiringWithinDays"/> matches the Expiring Stock
/// screen's default window so the badge and the list agree.
/// </summary>
public sealed record GetNavCountsQuery : IQuery<Result<NavCountsDto>>, IRequirePermission, IFacilityScopedReportQuery
{
    public const int ExpiringWithinDays = 90;

    public Guid? FacilityId { get; set; }

    public string PermissionCode => "inventory:dashboard:read";

    public string CrossFacilityPermissionCode => "inventory:reports:cross-facility:read";
}

/// <summary>
/// Thirty-second memory of the last answer per facility. The sidebar on every page of the module
/// asks every minute; the queues do not change faster than that, and one query per facility per
/// half-minute is the whole cost of the badges however many people have the module open.
///
/// Process-local on purpose: a stale badge for thirty seconds on one node is harmless, and the
/// value has no meaning outside this process.
/// </summary>
public sealed class NavCountsCache
{
    public static readonly TimeSpan TimeToLive = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<Guid, NavCountsDto> _entries = new();

    public bool TryGet(Guid? facilityId, DateTimeOffset now, out NavCountsDto counts)
    {
        if (_entries.TryGetValue(facilityId ?? Guid.Empty, out var cached) && now - cached.ComputedAt < TimeToLive)
        {
            counts = cached;
            return true;
        }

        counts = null!;
        return false;
    }

    public void Set(Guid? facilityId, NavCountsDto counts) => _entries[facilityId ?? Guid.Empty] = counts;
}

public sealed class GetNavCountsQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, NavCountsCache cache)
    : IRequestHandler<GetNavCountsQuery, Result<NavCountsDto>>
{
    public async Task<Result<NavCountsDto>> Handle(GetNavCountsQuery request, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        if (cache.TryGet(request.FacilityId, now, out var cached))
            return Result.Success(cached);

        // Scoping goes through the warehouse, the one place a facility is recorded for stock. A null
        // facility means the caller may see everything, and every filter below collapses to no-op.
        List<Guid>? warehouseIds = null;

        if (request.FacilityId is { } facilityId)
        {
            warehouseIds = await dbContext.Warehouses.AsNoTracking()
                .Where(w => w.FacilityId == facilityId)
                .Select(w => w.Id)
                .ToListAsync(cancellationToken);
        }

        var requisitions = await dbContext.PurchaseRequisitions.AsNoTracking()
            .Where(r => r.Status == PurchaseRequisitionStatus.Submitted || r.Status == PurchaseRequisitionStatus.PendingExternalApproval)
            .Where(r => request.FacilityId == null || r.FacilityId == request.FacilityId)
            .CountAsync(cancellationToken);

        var departmentRequisitions = await dbContext.DepartmentRequisitions.AsNoTracking()
            .Where(r => r.Status == DepartmentRequisitionStatus.Requested || r.Status == DepartmentRequisitionStatus.PendingExternalApproval)
            .Where(r => warehouseIds == null || warehouseIds.Contains(r.SupplyingWarehouseId))
            .CountAsync(cancellationToken);

        var asns = await dbContext.AdvanceShippingNotices.AsNoTracking()
            .Where(a => a.Status == AdvanceShippingNoticeStatus.Announced)
            .Where(a => warehouseIds == null || warehouseIds.Contains(a.WarehouseId))
            .CountAsync(cancellationToken);

        var receipts = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(g => g.Status == GoodsReceiptStatus.PendingInspection || g.Status == GoodsReceiptStatus.PartiallyInspected)
            .Where(g => warehouseIds == null || warehouseIds.Contains(g.WarehouseId))
            .CountAsync(cancellationToken);

        var pickLists = await dbContext.PickLists.AsNoTracking()
            .Where(p => p.Status == PickListStatus.Open || p.Status == PickListStatus.InProgress)
            .Where(p => warehouseIds == null || warehouseIds.Contains(p.SupplyingWarehouseId))
            .CountAsync(cancellationToken);

        // In transit counts for the receiving side: it is the destination's dock that has to act.
        var transfers = await dbContext.StockTransfers.AsNoTracking()
            .Where(t => t.Status == StockTransferStatus.Dispatched || t.Status == StockTransferStatus.InTransit)
            .Where(t => warehouseIds == null || warehouseIds.Contains(t.DestinationWarehouseId))
            .CountAsync(cancellationToken);

        var cycleCounts = await dbContext.CycleCounts.AsNoTracking()
            .Where(c => c.Status == CycleCountStatus.Planned || c.Status == CycleCountStatus.InProgress)
            .Where(c => warehouseIds == null || warehouseIds.Contains(c.WarehouseId))
            .CountAsync(cancellationToken);

        // A recall is not per warehouse -- a blocked batch is blocked everywhere.
        var recalls = await dbContext.ProductRecalls.AsNoTracking()
            .CountAsync(r => r.Status == ProductRecallStatus.Active, cancellationToken);

        var lowStock = await CountLowStockScopesAsync(warehouseIds, cancellationToken);
        var expiring = await CountExpiringLotsAsync(warehouseIds, DateOnly.FromDateTime(now.UtcDateTime), cancellationToken);

        var counts = new NavCountsDto(
            requisitions, departmentRequisitions, asns, receipts, pickLists, transfers, cycleCounts, recalls,
            lowStock, expiring, now);

        cache.Set(request.FacilityId, counts);

        return Result.Success(counts);
    }

    /// <summary>
    /// The same rule as the Warehouse Shortages report -- on hand at or below the warehouse par's
    /// reorder point, or the item's minimum where no par is set -- evaluated over the balance
    /// projection instead of the ledger. Only items with a threshold can be short, and there are few
    /// of those, so the balance read is bounded by them.
    /// </summary>
    private async Task<int> CountLowStockScopesAsync(List<Guid>? warehouseIds, CancellationToken cancellationToken)
    {
        var thresholds = await dbContext.Items.AsNoTracking()
            .Where(i => i.IsActive && i.MinQuantity != null)
            .Select(i => new { i.Id, MinQuantity = i.MinQuantity!.Value })
            .ToDictionaryAsync(i => i.Id, i => i.MinQuantity, cancellationToken);

        if (thresholds.Count == 0)
            return 0;

        var itemIds = thresholds.Keys.ToList();

        var warehousesQuery = dbContext.Warehouses.AsNoTracking().Where(w => w.IsActive);

        if (warehouseIds is not null)
            warehousesQuery = warehousesQuery.Where(w => warehouseIds.Contains(w.Id));

        var activeWarehouseIds = await warehousesQuery.Select(w => w.Id).ToListAsync(cancellationToken);

        var onHand = await dbContext.StockBalances.AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId) && activeWarehouseIds.Contains(b.WarehouseId))
            .GroupBy(b => new { b.ItemId, b.WarehouseId })
            .Select(g => new { g.Key.ItemId, g.Key.WarehouseId, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToListAsync(cancellationToken);

        var par = await dbContext.StockParLevels.AsNoTracking()
            .Where(p => p.IsActive && p.LocationId == null && itemIds.Contains(p.ItemId) && activeWarehouseIds.Contains(p.WarehouseId))
            .Select(p => new { p.ItemId, p.WarehouseId, p.ReorderPoint })
            .ToListAsync(cancellationToken);

        var parByScope = par.ToDictionary(p => (p.ItemId, p.WarehouseId), p => p.ReorderPoint);
        var onHandByScope = onHand.ToDictionary(b => (b.ItemId, b.WarehouseId), b => b.Quantity);

        // Every (item with a threshold, warehouse) pair is a scope, including the ones with no balance
        // row at all: an item never stocked at a warehouse is the shortest of all.
        var short_ = 0;

        foreach (var itemId in itemIds)
        {
            foreach (var warehouseId in activeWarehouseIds)
            {
                var quantity = onHandByScope.GetValueOrDefault((itemId, warehouseId), 0m);
                var threshold = parByScope.TryGetValue((itemId, warehouseId), out var reorderPoint) ? reorderPoint : thresholds[itemId];

                if (quantity <= threshold)
                    short_++;
            }
        }

        return short_;
    }

    /// <summary>Lots with expiry inside the window and something still on hand -- what the Expiring Stock screen lists.</summary>
    private async Task<int> CountExpiringLotsAsync(List<Guid>? warehouseIds, DateOnly today, CancellationToken cancellationToken)
    {
        var cutoff = today.AddDays(GetNavCountsQuery.ExpiringWithinDays);

        var lotIds = await dbContext.StockLots.AsNoTracking()
            .Where(l => l.ExpiryDate != null && l.ExpiryDate <= cutoff)
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);

        if (lotIds.Count == 0)
            return 0;

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.StockLotId != null && lotIds.Contains(b.StockLotId.Value))
            .Where(b => warehouseIds == null || warehouseIds.Contains(b.WarehouseId))
            .GroupBy(b => b.StockLotId!.Value)
            .Select(g => new { LotId = g.Key, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToListAsync(cancellationToken);

        return balances.Count(b => b.Quantity > 0);
    }
}
