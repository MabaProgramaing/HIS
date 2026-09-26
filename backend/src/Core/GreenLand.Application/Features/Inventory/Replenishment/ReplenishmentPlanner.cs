using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Replenishment;

/// <summary>
/// Computes replenishment suggestions from the planning inputs in spec §19.2, and records the inputs
/// alongside the answer so a planner can see how it was reached (§19.3).
///
/// **What this uses.** Average historical consumption from the ledger, supplier lead time from the
/// approved supplier-item relationship, safety stock and reorder point from the par level, quantity
/// already on order, and quantity already reserved.
///
/// **What this does not use, stated plainly rather than implied.** Seasonality, historical demand
/// variability, scheduled procedures and admissions, and supplier pack-size constraints are all named
/// in §19.2 and are not included. Each is a forecasting problem in its own right, and a suggestion
/// that claimed to account for seasonality by ignoring it would be worse than one that says it does
/// not. Pack-size rounding in particular belongs with the buyer, who can see the contract.
/// </summary>
public static class ReplenishmentPlanner
{
    /// <summary>
    /// How far back consumption is averaged. Ninety days is long enough to smooth a quiet fortnight
    /// and short enough that last year's demand pattern does not dominate this month's.
    /// </summary>
    public const int ConsumptionWindowDays = 90;

    public sealed record PlannedSuggestion(
        Guid ItemId,
        Guid WarehouseId,
        ReplenishmentAction Action,
        decimal SuggestedQuantity,
        decimal QuantityOnHand,
        decimal ReorderPoint,
        decimal ParQuantity,
        decimal SafetyStock,
        decimal AverageDailyConsumption,
        int? LeadTimeDays,
        decimal OnOrderQuantity,
        decimal ReservedQuantity,
        decimal LeadTimeDemand);

    /// <summary>
    /// Runs the §19.1 rule across the active par levels: where available stock is at or below the
    /// reorder point, work out what it would take to restore the target level.
    /// </summary>
    public static async Task<IReadOnlyList<PlannedSuggestion>> PlanAsync(
        IApplicationDbContext dbContext, Guid? warehouseId, CancellationToken cancellationToken)
    {
        var parLevelQuery = dbContext.StockParLevels.AsNoTracking().Where(p => p.IsActive);

        if (warehouseId is { } id)
            parLevelQuery = parLevelQuery.Where(p => p.WarehouseId == id);

        var parLevels = await parLevelQuery.ToListAsync(cancellationToken);

        if (parLevels.Count == 0)
            return [];

        var itemIds = parLevels.Select(p => p.ItemId).Distinct().ToList();
        var warehouseIds = parLevels.Select(p => p.WarehouseId).Distinct().ToList();

        var onHandByPair = await AvailableStockAsync(dbContext, itemIds, warehouseIds, cancellationToken);
        var consumptionByPair = await DailyConsumptionAsync(dbContext, itemIds, warehouseIds, cancellationToken);
        var onOrderByItem = await OnOrderQuantityAsync(dbContext, itemIds, cancellationToken);
        var reservedByPair = await ReservedQuantityAsync(dbContext, itemIds, warehouseIds, cancellationToken);
        var leadTimeByItem = await LeadTimeAsync(dbContext, itemIds, cancellationToken);

        var suggestions = new List<PlannedSuggestion>();

        foreach (var par in parLevels)
        {
            var key = (par.ItemId, par.WarehouseId);
            var onHand = onHandByPair.GetValueOrDefault(key);
            var reserved = reservedByPair.GetValueOrDefault(key);

            // Reserved stock is physically present but spoken for, so it cannot meet new demand.
            var available = onHand - reserved;

            if (available > par.ReorderPoint)
                continue;

            var onOrder = onOrderByItem.GetValueOrDefault(par.ItemId);
            var dailyConsumption = consumptionByPair.GetValueOrDefault(key);
            var leadTimeDays = leadTimeByItem.GetValueOrDefault(par.ItemId);
            var leadTimeDemand = leadTimeDays is { } days ? Math.Round(dailyConsumption * days, 4) : 0m;

            // Restore the target level, cover what will be consumed while the delivery is in transit,
            // and deduct what is already on its way -- otherwise every run would re-order the same
            // shortfall until the first delivery landed.
            var target = par.ParQuantity + leadTimeDemand;
            var quantity = Math.Round(target - available - onOrder, 4);

            if (quantity <= 0)
                continue;

            suggestions.Add(new PlannedSuggestion(
                par.ItemId, par.WarehouseId, ReplenishmentAction.PurchaseRequisition, quantity,
                onHand, par.ReorderPoint, par.ParQuantity, par.SafetyStock ?? 0m,
                dailyConsumption, leadTimeDays, onOrder, reserved, leadTimeDemand));
        }

        return suggestions;
    }

    /// <summary>
    /// On-hand available stock per (item, warehouse), summed from the balance projection in the
    /// database -- one row per scope comes back.
    /// </summary>
    private static Task<Dictionary<(Guid, Guid), decimal>> AvailableStockAsync(
        IApplicationDbContext dbContext, List<Guid> itemIds, List<Guid> warehouseIds, CancellationToken cancellationToken) =>
        QuantityByScopeAsync(dbContext, itemIds, warehouseIds, StockStatus.Available, cancellationToken);

    private static async Task<Dictionary<(Guid, Guid), decimal>> QuantityByScopeAsync(
        IApplicationDbContext dbContext, List<Guid> itemIds, List<Guid> warehouseIds, StockStatus status, CancellationToken cancellationToken)
    {
        return await dbContext.StockBalances.AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId)
                        && warehouseIds.Contains(b.WarehouseId)
                        && b.StockStatus == status)
            .GroupBy(b => new { b.ItemId, b.WarehouseId })
            .Select(g => new { g.Key.ItemId, g.Key.WarehouseId, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToDictionaryAsync(b => (b.ItemId, b.WarehouseId), b => b.Quantity, cancellationToken);
    }

    /// <summary>
    /// Mean daily consumption over the look-back window (spec §19.2, "average historical consumption").
    /// Counts issues and patient consumption -- what the hospital actually used -- rather than every
    /// outbound movement, since a transfer out is not consumption and would inflate the figure.
    /// </summary>
    private static async Task<Dictionary<(Guid, Guid), decimal>> DailyConsumptionAsync(
        IApplicationDbContext dbContext, List<Guid> itemIds, List<Guid> warehouseIds, CancellationToken cancellationToken)
    {
        var since = DateTimeOffset.UtcNow.AddDays(-ConsumptionWindowDays);

        // Windowed and totalled in the database. This used to read every issue ever recorded for
        // these items and then keep the look-back window, which grows without bound as the ledger
        // does, on a query that runs for every par level each time suggestions are generated.
        var rows = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => itemIds.Contains(t.ItemId)
                        && warehouseIds.Contains(t.WarehouseId)
                        && t.Type == InventoryTransactionType.Issue
                        && t.CreatedAt >= since)
            .GroupBy(t => new { t.ItemId, t.WarehouseId })
            .Select(g => new { g.Key.ItemId, g.Key.WarehouseId, Total = g.Sum(t => t.Quantity) })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            r => (r.ItemId, r.WarehouseId),
            r => Math.Round(r.Total / ConsumptionWindowDays, 6));
    }

    /// <summary>
    /// Quantity on approved purchase orders that has not yet arrived (spec §19.2, "open purchase
    /// orders and transfers"). Per item rather than per warehouse, matching how the open quantity is
    /// tracked on the order line.
    /// </summary>
    private static async Task<Dictionary<Guid, decimal>> OnOrderQuantityAsync(
        IApplicationDbContext dbContext, List<Guid> itemIds, CancellationToken cancellationToken)
    {
        var openStatuses = new[]
        {
            PurchaseOrderStatus.Approved, PurchaseOrderStatus.Sent, PurchaseOrderStatus.PartiallyReceived,
        };

        // Over-received lines owe nothing more; the clamp is a CASE inside the SUM.
        return await dbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => itemIds.Contains(l.ItemId))
            .Join(
                dbContext.PurchaseOrders.AsNoTracking().Where(o => openStatuses.Contains(o.Status)),
                l => l.PurchaseOrderId, o => o.Id,
                (l, o) => new { l.ItemId, l.OrderedQuantity, l.ReceivedQuantity })
            .GroupBy(l => l.ItemId)
            .Select(g => new
            {
                ItemId = g.Key,
                Outstanding = g.Sum(l => l.OrderedQuantity > l.ReceivedQuantity ? l.OrderedQuantity - l.ReceivedQuantity : 0m),
            })
            .ToDictionaryAsync(x => x.ItemId, x => x.Outstanding, cancellationToken);
    }

    /// <summary>Quantity held in the Reserved status (spec §19.2, "existing reservations").</summary>
    private static Task<Dictionary<(Guid, Guid), decimal>> ReservedQuantityAsync(
        IApplicationDbContext dbContext, List<Guid> itemIds, List<Guid> warehouseIds, CancellationToken cancellationToken) =>
        QuantityByScopeAsync(dbContext, itemIds, warehouseIds, StockStatus.Reserved, cancellationToken);

    /// <summary>
    /// Supplier lead time (spec §19.2). Takes the preferred approved supplier's figure, falling back
    /// to the shortest among approved suppliers -- the item can in principle be had that fast, which
    /// is the assumption a planner would make.
    ///
    /// This field has existed on SupplierItem since the supplier catalogue was built and was read by
    /// nothing until now.
    /// </summary>
    private static async Task<Dictionary<Guid, int?>> LeadTimeAsync(
        IApplicationDbContext dbContext, List<Guid> itemIds, CancellationToken cancellationToken)
    {
        // The pick -- preferred first, then shortest -- is a correlated subquery, so one row per item
        // comes back rather than the item's whole approved catalogue.
        var approved = dbContext.SupplierItems.AsNoTracking()
            .Where(si => si.IsApproved && si.LeadTimeDays != null);

        return await approved
            .Where(si => itemIds.Contains(si.ItemId))
            .Where(si => si.Id == approved
                .Where(x => x.ItemId == si.ItemId)
                .OrderByDescending(x => x.IsPreferred)
                .ThenBy(x => x.LeadTimeDays)
                .ThenBy(x => x.Id)
                .Select(x => x.Id)
                .First())
            .Select(si => new { si.ItemId, si.LeadTimeDays })
            .ToDictionaryAsync(si => si.ItemId, si => si.LeadTimeDays, cancellationToken);
    }
}
