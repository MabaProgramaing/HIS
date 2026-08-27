using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when an inventory adjustment is proposed (spec §24). The approval-start seam
/// (InventoryAdjustmentWorkflow) reacts to this — routing over the variance-quantity/value
/// thresholds — and Inventory records the outcome idempotently. With no published definition the
/// adjustment simply waits for inline authorization by a privileged user.
/// </summary>
public sealed class InventoryAdjustmentProposedDomainEvent(
    Guid inventoryAdjustmentId, string number, Guid warehouseId, decimal totalAbsoluteDifference, decimal totalValueImpact)
    : IDomainEvent
{
    public Guid InventoryAdjustmentId { get; } = inventoryAdjustmentId;

    public string Number { get; } = number;

    public Guid WarehouseId { get; } = warehouseId;

    public decimal TotalAbsoluteDifference { get; } = totalAbsoluteDifference;

    public decimal TotalValueImpact { get; } = totalValueImpact;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
