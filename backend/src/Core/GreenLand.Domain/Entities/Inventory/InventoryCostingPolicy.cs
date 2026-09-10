using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// Which costing method applies, and where.
///
/// There was no such choice before: <see cref="CostMethod"/> was descriptive metadata stamped on a
/// ledger row, never a selector, and <see cref="InventoryCostProjector"/> hardcoded weighted average
/// at every call site. A hospital that values its pharmacy stock on FIFO and everything else on
/// average had no way to say so.
///
/// Scoped exactly like <see cref="PickingStrategyPolicy"/> — item category, warehouse, facility, any
/// of them null for "anything" — and resolved the same way, most specific wins. Two policies that
/// both match is a configuration question, not a coin toss, so the ranking is explicit rather than
/// left to whatever the database returned first.
/// </summary>
public sealed class InventoryCostingPolicy : AuditableEntity
{
    public Guid? ItemCategoryId { get; private set; }

    public Guid? WarehouseId { get; private set; }

    public Guid? FacilityId { get; private set; }

    public CostMethod Method { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>
    /// How narrowly this policy is drawn. Same weighting as PickingStrategyPolicy: category outranks
    /// warehouse, which outranks facility, so a rule about a drug class beats a rule about a site.
    /// </summary>
    public int Specificity =>
        (ItemCategoryId is null ? 0 : 4) + (WarehouseId is null ? 0 : 2) + (FacilityId is null ? 0 : 1);

    private InventoryCostingPolicy()
    {
    }

    public static InventoryCostingPolicy Create(
        CostMethod method, Guid? itemCategoryId = null, Guid? warehouseId = null, Guid? facilityId = null)
    {
        if (method == CostMethod.ReceiptCost)
        {
            throw new ArgumentException(
                "ReceiptCost describes what a receipt was priced at; it is not a way to value what leaves the shelf.",
                nameof(method));
        }

        return new InventoryCostingPolicy
        {
            Method = method,
            ItemCategoryId = itemCategoryId,
            WarehouseId = warehouseId,
            FacilityId = facilityId,
        };
    }

    public bool Matches(Guid? itemCategoryId, Guid? warehouseId, Guid? facilityId) =>
        IsActive
        && (ItemCategoryId is null || ItemCategoryId == itemCategoryId)
        && (WarehouseId is null || WarehouseId == warehouseId)
        && (FacilityId is null || FacilityId == facilityId);

    public void SetActive(bool isActive) => IsActive = isActive;
}
