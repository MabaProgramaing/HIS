using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetWarehouseShortages;

/// <summary>
/// Flags (item, warehouse) pairs where on-hand stock has fallen at/below its reorder threshold, ranked
/// by severity, with supplier reorder suggestions ranked by purchase recency/frequency. Stock is
/// derived from the ledger (same rule as GetStockOverviewQueryHandler), never stored.
///
/// The threshold is the warehouse's own par level where one is configured (spec §23), falling back to
/// the item-level MinQuantity otherwise. That fallback matters: one global minimum cannot be right for
/// both the main store and a ward trolley, so a per-warehouse level always wins over it.
/// </summary>
public sealed class GetWarehouseShortagesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetWarehouseShortagesQuery, Result<WarehouseShortageReportDto>>
{
    public async Task<Result<WarehouseShortageReportDto>> Handle(
        GetWarehouseShortagesQuery request, CancellationToken cancellationToken)
    {
        var itemsWithThreshold = await dbContext.Items.AsNoTracking()
            .Where(i => i.IsActive && i.MinQuantity != null)
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName, MinQuantity = i.MinQuantity!.Value })
            .ToListAsync(cancellationToken);

        if (itemsWithThreshold.Count == 0)
            return Result.Success(new WarehouseShortageReportDto(new WarehouseShortageSummaryDto(0, 0, 0, 0, 0, 0), []));

        var itemIds = itemsWithThreshold.Select(i => i.Id).ToList();

        // Scoped at the warehouse set: every balance, par level and zero-stock scope below is keyed off it.
        var warehousesQuery = dbContext.Warehouses.AsNoTracking()
            .Where(w => w.IsActive)
            .InFacility(dbContext, request.FacilityId, w => w.Id);

        if (request.WarehouseId is not null)
            warehousesQuery = warehousesQuery.Where(w => w.Id == request.WarehouseId);

        var warehouses = await warehousesQuery
            .Select(w => new { w.Id, w.Code, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var warehouseIds = warehouses.Keys.ToList();

        // One row per (item, warehouse) from a grouped conditional SUM -- the ledger rows themselves
        // stay in the database.
        var balancesByScope = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => itemIds.Contains(t.ItemId) && warehouseIds.Contains(t.WarehouseId))
            .GroupBy(t => new { t.ItemId, t.WarehouseId })
            .Select(g => new
            {
                g.Key.ItemId,
                g.Key.WarehouseId,
                QuantityOnHand = g.Sum(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity)
            })
            .ToListAsync(cancellationToken);

        // Items with a threshold but zero movement in a warehouse have no ledger rows at all --
        // synthesize a zero-balance scope for them so a never-stocked item still surfaces as a
        // (critical) shortage instead of silently being invisible until someone posts a transaction.
        var scopesWithHistory = balancesByScope.Select(b => (b.ItemId, b.WarehouseId)).ToHashSet();

        var zeroBalanceScopes = itemsWithThreshold
            .SelectMany(item => warehouseIds
                .Where(warehouseId => !scopesWithHistory.Contains((item.Id, warehouseId)))
                .Select(warehouseId => new { ItemId = item.Id, WarehouseId = warehouseId, QuantityOnHand = 0m }));

        var itemsById = itemsWithThreshold.ToDictionary(i => i.Id);

        // Warehouse-specific par levels override the item's global minimum for that warehouse.
        var parLevels = await dbContext.StockParLevels.AsNoTracking()
            .Where(p => p.IsActive && p.LocationId == null && itemIds.Contains(p.ItemId) && warehouseIds.Contains(p.WarehouseId))
            .Select(p => new { p.ItemId, p.WarehouseId, p.ReorderPoint })
            .ToListAsync(cancellationToken);

        var parByScope = parLevels.ToDictionary(p => (p.ItemId, p.WarehouseId), p => p.ReorderPoint);

        var shortageScopes = balancesByScope
            .Concat(zeroBalanceScopes)
            .Where(b => itemsById.ContainsKey(b.ItemId) && warehouses.ContainsKey(b.WarehouseId))
            .Where(b => b.QuantityOnHand <= (parByScope.TryGetValue((b.ItemId, b.WarehouseId), out var par)
                ? par
                : itemsById[b.ItemId].MinQuantity))
            .ToList();

        var shortageItemIds = shortageScopes.Select(s => s.ItemId).Distinct().ToList();

        // Purchase history folded per (item, supplier) in the database: last order date, order count and
        // total quantity are aggregates, and every order line ever raised for these items is not a
        // result set this report needs.
        var supplierHistory = await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => shortageItemIds.Contains(l.ItemId))
            .Join(dbContext.PurchaseOrders.AsNoTracking(), l => l.PurchaseOrderId, p => p.Id, (l, p) => new
            {
                l.ItemId,
                p.SupplierId,
                p.CreatedAt,
                l.OrderedQuantity
            })
            .GroupBy(h => new { h.ItemId, h.SupplierId })
            .Select(g => new
            {
                g.Key.ItemId,
                g.Key.SupplierId,
                LastOrderedAt = g.Max(h => h.CreatedAt),
                OrderCount = g.Count(),
                TotalQuantityOrdered = g.Sum(h => h.OrderedQuantity)
            })
            .ToListAsync(cancellationToken);

        var supplierIds = supplierHistory.Select(h => h.SupplierId).Distinct().ToList();

        var suppliersById = await dbContext.Suppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Name, s.ArabicName })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var lines = shortageScopes.Select(scope =>
        {
            var item = itemsById[scope.ItemId];
            var warehouse = warehouses[scope.WarehouseId];
            var shortageQuantity = item.MinQuantity - scope.QuantityOnHand;
            var severity = ClassifySeverity(scope.QuantityOnHand, item.MinQuantity);

            var suggestedSuppliers = supplierHistory
                .Where(h => h.ItemId == scope.ItemId && suppliersById.ContainsKey(h.SupplierId))
                .OrderByDescending(s => s.LastOrderedAt)
                .Take(5)
                .Select((s, index) => new SuggestedSupplierDto(
                    s.SupplierId,
                    suppliersById[s.SupplierId].Name,
                    suppliersById[s.SupplierId].ArabicName,
                    s.LastOrderedAt,
                    s.OrderCount,
                    s.TotalQuantityOrdered,
                    index == 0))
                .ToList();

            return new WarehouseShortageLineDto(
                item.Id,
                item.Code,
                item.Name,
                item.ArabicName,
                warehouse.Id,
                warehouse.Code,
                warehouse.Name,
                warehouse.ArabicName,
                scope.QuantityOnHand,
                item.MinQuantity,
                shortageQuantity,
                severity,
                suggestedSuppliers);
        });

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            lines = lines.Where(l =>
                l.ItemCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                l.ItemName.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var result = lines
            .OrderBy(l => l.Severity)
            .ThenByDescending(l => l.ShortageQuantity)
            .ToList();

        var summary = new WarehouseShortageSummaryDto(
            result.Count,
            result.Count(l => l.Severity == ShortageSeverity.Critical),
            result.Count(l => l.Severity == ShortageSeverity.High),
            result.Count(l => l.Severity == ShortageSeverity.Medium),
            result.Count(l => l.Severity == ShortageSeverity.Low),
            result.Sum(l => l.ShortageQuantity));

        return Result.Success(new WarehouseShortageReportDto(summary, result));
    }

    private static ShortageSeverity ClassifySeverity(decimal quantityOnHand, decimal minQuantity)
    {
        if (quantityOnHand <= 0)
            return ShortageSeverity.Critical;

        if (minQuantity <= 0)
            return ShortageSeverity.Low;

        var ratio = quantityOnHand / minQuantity;

        if (ratio <= 0.25m)
            return ShortageSeverity.High;

        if (ratio <= 0.5m)
            return ShortageSeverity.Medium;

        return ShortageSeverity.Low;
    }
}
