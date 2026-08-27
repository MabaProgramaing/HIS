using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>Raised when a warehouse-to-warehouse transfer is posted (spec §36 StockTransferred).</summary>
public sealed class StockTransferredDomainEvent(
    Guid warehouseTransferId, string number, Guid sourceWarehouseId, Guid destinationWarehouseId, int lineCount)
    : IDomainEvent
{
    public Guid WarehouseTransferId { get; } = warehouseTransferId;

    public string Number { get; } = number;

    public Guid SourceWarehouseId { get; } = sourceWarehouseId;

    public Guid DestinationWarehouseId { get; } = destinationWarehouseId;

    public int LineCount { get; } = lineCount;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
