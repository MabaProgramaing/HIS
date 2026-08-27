using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when an item's available stock in a warehouse falls at/below its reorder point after an
/// outbound movement (spec §36 StockLowDetected / §19.1). Notification-worthy; no local notification
/// engine — the shared platform maps it to recipients/channels (spec §37.3).
/// </summary>
public sealed class StockLowDetectedDomainEvent(
    Guid itemId, Guid warehouseId, decimal availableQuantity, decimal reorderPoint)
    : IDomainEvent
{
    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public decimal AvailableQuantity { get; } = availableQuantity;

    public decimal ReorderPoint { get; } = reorderPoint;

    public bool IsStockOut { get; } = availableQuantity <= 0;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
