using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.SupplierContracts;

/// <summary>
/// Prices purchase order lines against the supplier contract in force and records any variance
/// (spec §27.3: "when an active contract applies, the system displays the contract price and flags
/// PO price variance"). This is the §43 "Supplier Contract Variance" scenario.
///
/// It flags and never blocks. A buyer may have a legitimate reason to pay off-contract -- an urgent
/// order, a stockout at the contracted supplier -- and refusing the purchase order outright would
/// only push the work outside the system, which is worse than recording it and asking about it.
/// </summary>
public static class ContractPricingService
{
    /// <summary>
    /// How far a price may drift from the contract before it is worth somebody's attention. Small
    /// departures are usually rounding or a currency conversion rather than a commercial decision.
    /// </summary>
    public const decimal DefaultTolerancePercent = 5m;

    /// <summary>
    /// Applies the check to every line of a purchase order. A line with no contract in force is left
    /// alone: not every purchase happens under an agreement, and marking those as "no variance"
    /// would blur the difference between on-contract and not-under-contract.
    /// </summary>
    public static async Task ApplyAsync(
        IApplicationDbContext dbContext,
        PurchaseOrder purchaseOrder,
        DateOnly onDate,
        CancellationToken cancellationToken,
        decimal tolerancePercent = DefaultTolerancePercent)
    {
        var itemIds = purchaseOrder.Lines.Select(l => l.ItemId).Distinct().ToList();

        if (itemIds.Count == 0)
            return;

        // Loaded whole and judged in memory: IsActiveOn and the volume-break selection are domain
        // rules, and pushing them into SQL would mean maintaining a second copy of them.
        var contracts = await dbContext.SupplierContracts.AsNoTracking()
            .Include(c => c.Lines).ThenInclude(l => l.VolumeBreaks)
            .Where(c => c.SupplierId == purchaseOrder.SupplierId && c.Status == SupplierContractStatus.Active)
            .ToListAsync(cancellationToken);

        if (contracts.Count == 0)
            return;

        foreach (var line in purchaseOrder.Lines.ToList())
        {
            var contract = ContractFor(contracts, purchaseOrder.WarehouseId, line.ItemId, onDate);

            if (contract is null)
                continue;

            var price = contract.PriceFor(line.ItemId, line.OrderedQuantity, onDate);

            if (price is null)
                continue;

            purchaseOrder.RecordContractPriceCheck(
                line.Id, contract.Id, contract.ContractNumber, price.Value, tolerancePercent);
        }
    }

    /// <summary>
    /// The contract that applies to an item for a facility. A contract scoped to this warehouse wins
    /// over a group-wide one: the whole reason to negotiate a facility-specific price is that it
    /// should take precedence where it applies.
    /// </summary>
    private static SupplierContract? ContractFor(
        IReadOnlyCollection<SupplierContract> contracts, Guid warehouseId, Guid itemId, DateOnly onDate) =>
        contracts
            .Where(c => c.IsActiveOn(onDate)
                        && (c.FacilityWarehouseId is null || c.FacilityWarehouseId == warehouseId)
                        && c.LineFor(itemId, onDate) is not null)
            .OrderByDescending(c => c.FacilityWarehouseId == warehouseId)
            .ThenByDescending(c => c.EffectiveFrom)
            .FirstOrDefault();
}
