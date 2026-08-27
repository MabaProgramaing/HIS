using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockOverview;

/// <summary>
/// Aggregates the ledger by (item, warehouse) instead of storing balances, matching the
/// "stock balances must be reconstructable from the ledger" rule (spec section 10 / rule 18)
/// that GetStockBalanceQueryHandler already follows for a single item/warehouse pair.
/// </summary>
public sealed class GetStockOverviewQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStockOverviewQuery, Result<IReadOnlyList<StockOverviewLineDto>>>
{
    public async Task<Result<IReadOnlyList<StockOverviewLineDto>>> Handle(
        GetStockOverviewQuery request, CancellationToken cancellationToken)
    {
        var transactionsQuery = dbContext.InventoryTransactions.AsNoTracking();

        if (request.WarehouseId is not null)
            transactionsQuery = transactionsQuery.Where(t => t.WarehouseId == request.WarehouseId);

        // Materialize before grouping/summing: the conditional IsInbound(...) ? Quantity : -Quantity
        // expression is a static method call that Npgsql cannot translate inside a GroupBy/Sum
        // aggregate (it only surfaces at runtime as a 500, since EF happily builds the query but the
        // provider rejects it) -- the same pattern GetWarehouseShortagesQueryHandler already uses.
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
            .ToList();

        if (request.ExcludeZeroBalance)
            balances = balances.Where(b => b.QuantityOnHand != 0).ToList();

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

        var lines = balances
            .Where(b => items.ContainsKey(b.ItemId) && warehouses.ContainsKey(b.WarehouseId))
            .Select(b =>
            {
                var item = items[b.ItemId];
                var warehouse = warehouses[b.WarehouseId];

                return new StockOverviewLineDto(
                    item.Id, item.Code, item.Name, item.ArabicName, warehouse.Id, warehouse.Code, warehouse.Name, warehouse.ArabicName, b.QuantityOnHand);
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

        return Result.Success<IReadOnlyList<StockOverviewLineDto>>(result);
    }
}
