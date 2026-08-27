using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Common;

/// <summary>
/// Keeps the <see cref="StockBalance"/> projection in step with the ledger. Called for each
/// <see cref="InventoryTransaction"/> after it is appended, inside the same transaction, so the
/// projection commits atomically with the ledger row (spec §35, §39). Never the source of truth —
/// <c>RebuildStockBalanceCommand</c> reconstructs the whole table from the ledger.
/// </summary>
public static class StockBalanceProjector
{
    /// <summary>Applies a single transaction's signed effect to its (item, warehouse, location, lot, status) bucket.</summary>
    public static async Task ApplyAsync(IApplicationDbContext dbContext, InventoryTransaction tx, CancellationToken cancellationToken)
    {
        var delta = tx.SignedQuantity;
        if (delta == 0)
            return;

        var row = await dbContext.StockBalances
            .FirstOrDefaultAsync(
                b => b.ItemId == tx.ItemId
                     && b.WarehouseId == tx.WarehouseId
                     && b.LocationId == tx.LocationId
                     && b.StockLotId == tx.StockLotId
                     && b.StockStatus == tx.StockStatus,
                cancellationToken);

        if (row is null)
        {
            dbContext.StockBalances.Add(StockBalance.Create(
                tx.ItemId, tx.WarehouseId, tx.LocationId, tx.StockLotId, tx.StockStatus, delta));
        }
        else
        {
            row.Adjust(delta);
        }
    }

    /// <summary>
    /// Rebuilds the projection for one item/warehouse (or the whole table when both are null) from
    /// the authoritative ledger — used by the reconciliation command and after a bulk import.
    /// </summary>
    public static async Task<int> RebuildAsync(
        IApplicationDbContext dbContext, Guid? itemId, Guid? warehouseId, CancellationToken cancellationToken)
    {
        var query = dbContext.InventoryTransactions.AsNoTracking();
        if (itemId is { } i) query = query.Where(t => t.ItemId == i);
        if (warehouseId is { } w) query = query.Where(t => t.WarehouseId == w);

        var rows = await query
            .Select(t => new { t.ItemId, t.WarehouseId, t.LocationId, t.StockLotId, t.StockStatus, t.Type, t.Quantity })
            .ToListAsync(cancellationToken);

        var recomputed = rows
            .GroupBy(t => new { t.ItemId, t.WarehouseId, t.LocationId, t.StockLotId, t.StockStatus })
            .Select(g => new
            {
                g.Key,
                Quantity = g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity),
            })
            .Where(x => x.Quantity != 0)
            .ToList();

        // Clear the affected slice, then re-insert.
        var existing = dbContext.StockBalances.AsQueryable();
        if (itemId is { } ii) existing = existing.Where(b => b.ItemId == ii);
        if (warehouseId is { } ww) existing = existing.Where(b => b.WarehouseId == ww);
        dbContext.StockBalances.RemoveRange(await existing.ToListAsync(cancellationToken));

        foreach (var x in recomputed)
        {
            dbContext.StockBalances.Add(StockBalance.Create(
                x.Key.ItemId, x.Key.WarehouseId, x.Key.LocationId, x.Key.StockLotId, x.Key.StockStatus, x.Quantity));
        }

        return recomputed.Count;
    }
}
