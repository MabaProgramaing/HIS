using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when stock has actually been destroyed and the DisposalOut entry posted (spec §21.2, §36).
/// Unlike most inventory events this one describes something irreversible, so downstream consumers
/// (finance write-off, waste reporting, recall closure) can treat it as final rather than provisional.
/// </summary>
public sealed class StockDisposedDomainEvent(
    Guid disposalRequestId,
    string number,
    Guid itemId,
    Guid warehouseId,
    Guid? stockLotId,
    decimal quantity,
    string reason,
    string method,
    DateTimeOffset disposedAt) : IDomainEvent
{
    public Guid DisposalRequestId { get; } = disposalRequestId;

    public string Number { get; } = number;

    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public Guid? StockLotId { get; } = stockLotId;

    public decimal Quantity { get; } = quantity;

    public string Reason { get; } = reason;

    /// <summary>The regulated waste stream the goods left through — what an inspector asks about.</summary>
    public string Method { get; } = method;

    public DateTimeOffset DisposedAt { get; } = disposedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
