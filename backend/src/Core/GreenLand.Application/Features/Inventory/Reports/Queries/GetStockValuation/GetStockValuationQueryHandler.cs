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

        var rawTransactions = await transactionsQuery
            .Select(t => new { t.ItemId, t.WarehouseId, t.Type, t.Quantity })
            .ToListAsync(cancellationToken);

        var balances = rawTransactions
            .GroupBy(t => new { t.ItemId, t.WarehouseId })
            .Select(g => new
            {
                g.Key.ItemId,
                g.Key.WarehouseId,
                QuantityOnHand = g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity)
            })
            .Where(b => b.QuantityOnHand != 0)
            .ToList();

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

        // Fallback for stock received before costing existed: most recent receipt (by ReceivedAt) with
        // a recorded UnitCost, per item -- materialized first since the max-by-date pick per item
        // happens in memory, same reasoning as above.
        var costRows = await dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => itemIds.Contains(l.ItemId) && l.UnitCost != null)
            .Join(dbContext.GoodsReceipts.AsNoTracking(), l => l.GoodsReceiptId, r => r.Id, (l, r) => new
            {
                l.ItemId,
                r.ReceivedAt,
                l.UnitCost
            })
            .ToListAsync(cancellationToken);

        var latestCostByItem = costRows
            .GroupBy(c => c.ItemId)
            .Select(g => g.OrderByDescending(c => c.ReceivedAt).First())
            .ToDictionary(c => c.ItemId, c => c.UnitCost!.Value);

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
