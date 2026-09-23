using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;

/// <summary>
/// Values stock at the maintained weighted-average cost per (item, warehouse) -- the same figure the
/// ledger rows were costed at (spec §25.1). Falls back to the most recent goods-receipt price only
/// for items received before costing existed, and never defaults an unknown cost to zero: an
/// unpriced item is flagged HasKnownCost=false rather than silently valued at 0.
///
/// The fallback is per item and warehouse, and each line reports which basis it used, so the summary
/// can state how much of the total still rests on the old approximation.
///
/// Stock is derived from the ledger (same rule as GetStockOverviewQueryHandler/
/// GetWarehouseShortagesQueryHandler): materialize to a list before GroupBy/Sum because the
/// conditional IsInbound(...) ? Quantity : -Quantity expression cannot be translated by Npgsql
/// inside an aggregate.
/// </summary>
public sealed class GetStockValuationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStockValuationQuery, Result<StockValuationReportDto>>
{
    public async Task<Result<StockValuationReportDto>> Handle(
        GetStockValuationQuery request, CancellationToken cancellationToken)
    {
        var transactionsQuery = dbContext.InventoryTransactions.AsNoTracking();

        if (request.WarehouseId is not null)
            transactionsQuery = transactionsQuery.Where(t => t.WarehouseId == request.WarehouseId);

        // Facility scoping runs through the warehouse rather than a column on the transaction. The
        // ledger's governing rule is one source of truth, and a facility field copied onto every
        // movement would be a second one to keep in step. FacilityScopeBehavior has already forced
        // this to the caller's own facility where a restriction applies, so by here it is trustworthy.
        if (request.FacilityId is { } facilityId)
        {
            var facilityWarehouseIds = dbContext.Warehouses.AsNoTracking()
                .Where(w => w.FacilityId == facilityId)
                .Select(w => w.Id);

            transactionsQuery = transactionsQuery.Where(t => facilityWarehouseIds.Contains(t.WarehouseId));
        }

        // One row per (item, warehouse) from a grouped conditional SUM in the database; the ledger
        // rows themselves never leave it.
        var balances = await transactionsQuery
            .GroupBy(t => new { t.ItemId, t.WarehouseId })
            .Select(g => new
            {
                g.Key.ItemId,
                g.Key.WarehouseId,
                QuantityOnHand = g.Sum(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity)
            })
            .Where(b => b.QuantityOnHand != 0)
            .ToListAsync(cancellationToken);

        if (balances.Count == 0)
        {
            return Result.Success(StockValuationReportDto.Create(
                new StockValuationSummaryDto(0, 0, 0, 0, 0, 0), []));
        }

        var itemIds = balances.Select(b => b.ItemId).Distinct().ToList();
        var warehouseIds = balances.Select(b => b.WarehouseId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Code, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        // The maintained average, keyed by the pair it is maintained for. This is the primary basis.
        var costStates = await dbContext.ItemCostStates.AsNoTracking()
            .Where(c => itemIds.Contains(c.ItemId) && c.AverageUnitCost > 0)
            .Select(c => new { c.ItemId, c.WarehouseId, c.AverageUnitCost })
            .ToListAsync(cancellationToken);

        var averageByPair = costStates.ToDictionary(c => (c.ItemId, c.WarehouseId), c => c.AverageUnitCost);

        // Fallback for stock received before costing existed: the most recent priced receipt line per
        // item. Receipt-line ids are time-ordered GUIDs, so "latest" is the greatest id -- a correlated
        // subquery that returns one row per item instead of every priced line the item ever had.
        // (Ordering by ReceivedAt would say the same thing but not translate on SQLite.)
        var pricedLines = dbContext.GoodsReceiptLines.AsNoTracking().Where(l => l.UnitCost != null);

        var latestCostByItem = await pricedLines
            .Where(l => itemIds.Contains(l.ItemId))
            .Where(l => l.Id == pricedLines
                .Where(x => x.ItemId == l.ItemId)
                .OrderByDescending(x => x.Id)
                .Select(x => x.Id)
                .First())
            .Select(l => new { l.ItemId, UnitCost = l.UnitCost!.Value })
            .ToDictionaryAsync(l => l.ItemId, l => l.UnitCost, cancellationToken);

        var lines = balances
            .Where(b => items.ContainsKey(b.ItemId) && warehouses.ContainsKey(b.WarehouseId))
            .Select(b =>
            {
                var item = items[b.ItemId];
                var warehouse = warehouses[b.WarehouseId];
                decimal? unitCost = null;
                CostMethod? costMethod = null;

                if (averageByPair.TryGetValue((b.ItemId, b.WarehouseId), out var average))
                {
                    unitCost = average;
                    costMethod = CostMethod.WeightedAverage;
                }
                else if (latestCostByItem.TryGetValue(b.ItemId, out var receiptCost))
                {
                    unitCost = receiptCost;
                    costMethod = CostMethod.ReceiptCost;
                }

                var hasKnownCost = unitCost is not null;

                return new StockValuationLineDto(
                    item.Id,
                    item.Code,
                    item.Name,
                    item.ArabicName,
                    warehouse.Id,
                    warehouse.Code,
                    warehouse.Name,
                    warehouse.ArabicName,
                    b.QuantityOnHand,
                    unitCost,
                    unitCost * b.QuantityOnHand,
                    hasKnownCost,
                    costMethod);
            });

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            lines = lines.Where(l =>
                l.ItemCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                l.ItemName.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var result = lines
            .OrderBy(l => l.ItemCode).ThenBy(l => l.WarehouseCode)
            .ToList();

        var summary = new StockValuationSummaryDto(
            result.Count,
            result.Count(l => l.HasKnownCost),
            result.Count(l => !l.HasKnownCost),
            result.Sum(l => l.EstimatedValue ?? 0),
            result.Count(l => l.CostMethod == CostMethod.WeightedAverage),
            result.Count(l => l.CostMethod == CostMethod.ReceiptCost));

        return Result.Success(StockValuationReportDto.Create(summary, result));
    }
}
