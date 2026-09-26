using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a disposal is submitted for approval (spec §21.2, §37). The workflow start seam
/// listens for this. Carries the estimated value because that is the fact an approval threshold is
/// usually configured against — a routine expired-box write-off and a five-figure cold-chain loss
/// should not need the same signature.
/// </summary>
public sealed class DisposalRequestedDomainEvent(
    Guid disposalRequestId,
    string number,
    Guid itemId,
    Guid warehouseId,
    decimal quantity,
    string reason,
    string method,
    decimal? estimatedValue) : IDomainEvent
{
    public Guid DisposalRequestId { get; } = disposalRequestId;

    public string Number { get; } = number;

    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    public decimal Quantity { get; } = quantity;

    public string Reason { get; } = reason;

    public string Method { get; } = method;

    public decimal? EstimatedValue { get; } = estimatedValue;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
