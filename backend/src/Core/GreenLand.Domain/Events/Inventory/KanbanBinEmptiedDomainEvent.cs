using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a kanban bin is flagged empty (spec §23, §36). This is the replenishment signal itself
/// -- not a threshold crossing computed from balances, but the physical fact that someone turned a
/// card. Consumers raise the refill: the bin quantity is the refill quantity, by construction.
/// </summary>
public sealed class KanbanBinEmptiedDomainEvent(
    Guid kanbanBinId,
    Guid stockParLevelId,
    Guid itemId,
    Guid warehouseId,
    Guid? locationId,
    string binCode,
    decimal binQuantity,
    DateTimeOffset emptiedAt) : IDomainEvent
{
    public Guid KanbanBinId { get; } = kanbanBinId;

    public Guid StockParLevelId { get; } = stockParLevelId;

    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public Guid? LocationId { get; } = locationId;

    public string BinCode { get; } = binCode;

    /// <summary>A full bin's worth -- what a refill delivers.</summary>
    public decimal BinQuantity { get; } = binQuantity;

    public DateTimeOffset EmptiedAt { get; } = emptiedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
