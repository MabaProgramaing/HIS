using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;

/// <summary>
/// Approximates stock value as last-known-unit-cost x current-on-hand-quantity, NOT true FIFO or
/// weighted-average costing (see StockValuationReportDto's doc comment and ApproximationNote --
/// this is a deliberate, disclosed limitation, not an oversight). Cost comes from the most recent
/// GoodsReceiptLine.UnitCost for the item (what was actually paid on arrival), never
/// PurchaseOrderLine.UnitCost (only the agreed/quoted price) and never defaulted to zero when
/// unknown -- an unpriced item is flagged HasKnownCost=false, not silently valued at 0.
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
                new StockValuationSummaryDto(0, 0, 0, 0), []));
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

        // Most recent receipt (by ReceivedAt) with a recorded UnitCost, per item -- materialize first
        // since we need to pick the max-by-date row per item in memory, same reasoning as above.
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
                var hasKnownCost = latestCostByItem.TryGetValue(b.ItemId, out var unitCost);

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
                    hasKnownCost ? unitCost : null,
                    hasKnownCost ? unitCost * b.QuantityOnHand : null,
                    hasKnownCost);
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
            result.Sum(l => l.EstimatedValue ?? 0));

        return Result.Success(StockValuationReportDto.Create(summary, result));
    }
}
