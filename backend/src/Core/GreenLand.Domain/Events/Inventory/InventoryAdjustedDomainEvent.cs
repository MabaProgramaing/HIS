using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when an inventory adjustment is posted to the ledger after authorization (spec §36 InventoryAdjusted).</summary>
public sealed class InventoryAdjustedDomainEvent(
    Guid inventoryAdjustmentId, string number, Guid warehouseId, int lineCount, decimal totalValueImpact)
    : IDomainEvent
{
    public Guid InventoryAdjustmentId { get; } = inventoryAdjustmentId;

    public string Number { get; } = number;

    public Guid WarehouseId { get; } = warehouseId;

    public int LineCount { get; } = lineCount;

    public decimal TotalValueImpact { get; } = totalValueImpact;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
