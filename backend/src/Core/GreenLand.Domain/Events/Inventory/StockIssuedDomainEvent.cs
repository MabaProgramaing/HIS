using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when stock is issued out of a warehouse (spec §36 StockIssued).</summary>
public sealed class StockIssuedDomainEvent(
    Guid inventoryTransactionId, Guid itemId, Guid warehouseId, decimal quantity, Guid? destinationWarehouseId)
    : IDomainEvent
{
    public Guid InventoryTransactionId { get; } = inventoryTransactionId;

    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public decimal Quantity { get; } = quantity;

    public Guid? DestinationWarehouseId { get; } = destinationWarehouseId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
