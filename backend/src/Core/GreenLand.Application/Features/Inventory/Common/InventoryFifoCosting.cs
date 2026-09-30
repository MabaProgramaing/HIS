using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Common;

/// <summary>
/// First-in-first-out costing: which layers an outbound movement eats, and what that makes it worth.
///
/// <see cref="CostMethod.Fifo"/> sat in the enum unassigned since costing was built, because nothing
/// recorded that the first hundred units cost 2.00 and the next hundred cost 2.40 —
/// <see cref="ItemCostState"/> folds a receipt into a running average and by construction forgets it.
/// <see cref="InventoryCostLayer"/> remembers, and this consumes those layers oldest-first.
/// </summary>
public static class InventoryFifoCosting
{
    /// <summary>Records a purchase as a layer FIFO can later draw from.</summary>
    public static void AddLayer(
        IApplicationDbContext dbContext,
        InventoryTransaction tx,
        decimal unitCost,
        string currencyCode,
        DateTimeOffset receivedAt,
        Guid? goodsReceiptLineId = null)
    {
        if (tx.Quantity <= 0 || unitCost < 0)
            return;

        dbContext.InventoryCostLayers.Add(
            InventoryCostLayer.Create(tx.ItemId, tx.WarehouseId, tx.Quantity, unitCost, receivedAt, currencyCode, goodsReceiptLineId));
    }

    /// <summary>
    /// Consumes <paramref name="quantity"/> from the oldest layers and returns the blended unit cost
    /// of what was taken.
    ///
    /// Returns null when the layers cannot cover the movement — stock that arrived before FIFO was
    /// switched on, or a negative-stock correction. The caller falls back to the weighted average
    /// rather than inventing a price, because a wrong cost is worse than an honest older one, and
    /// costing that silently guessed would be the hardest kind of error to notice.
    /// </summary>
    public static async Task<decimal?> ConsumeAsync(
        IApplicationDbContext dbContext,
        Guid itemId,
        Guid warehouseId,
        decimal quantity,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            return null;

        var layers = await dbContext.InventoryCostLayers
            .Where(l => l.ItemId == itemId && l.WarehouseId == warehouseId && l.QuantityRemaining > 0)
            .OrderBy(l => l.ReceivedAt)
            .ThenBy(l => l.Id)
            .ToListAsync(cancellationToken);

        var available = layers.Sum(l => l.QuantityRemaining);

        if (available < quantity)
            return null;

        var outstanding = quantity;
        var totalCost = 0m;

        foreach (var layer in layers)
        {
            if (outstanding <= 0)
                break;

            var taken = layer.Consume(outstanding);
            totalCost += taken * layer.UnitCost;
            outstanding -= taken;
        }

        return Math.Round(totalCost / quantity, 6);
    }

    /// <summary>
    /// The costing method in force for an item in a warehouse, most specific policy winning. Weighted
    /// average when nothing says otherwise, which is what every movement used before policies existed.
    /// </summary>
    public static async Task<CostMethod> ResolveMethodAsync(
        IApplicationDbContext dbContext,
        Guid itemId,
        Guid warehouseId,
        CancellationToken cancellationToken)
    {
        var policies = await dbContext.InventoryCostingPolicies.AsNoTracking()
            .Where(p => p.IsActive)
            .ToListAsync(cancellationToken);

        if (policies.Count == 0)
            return CostMethod.WeightedAverage;

        var itemCategoryId = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == itemId)
            .Select(i => (Guid?)i.CategoryId)
            .FirstOrDefaultAsync(cancellationToken);

        var facilityId = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == warehouseId)
            .Select(w => w.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);

        var match = policies
            .Where(p => p.Matches(itemCategoryId, warehouseId, facilityId))
            .OrderByDescending(p => p.Specificity)
            .FirstOrDefault();

        return match?.Method ?? CostMethod.WeightedAverage;
    }
}
