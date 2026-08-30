using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised when a supplier confirms a delivery date later than the one requested (spec §6.6). The
/// delay is notification-worthy: the requesting department may need to re-plan, and the lateness
/// feeds the supplier scorecard (P70).
/// </summary>
public sealed class ShipmentDelayedDomainEvent(
    Guid purchaseOrderId, string number, Guid supplierId, Guid purchaseOrderLineId,
    DateOnly requestedDate, DateOnly confirmedDate)
    : IDomainEvent
{
    public Guid PurchaseOrderId { get; } = purchaseOrderId;

    public string Number { get; } = number;

    public Guid SupplierId { get; } = supplierId;

    public Guid PurchaseOrderLineId { get; } = purchaseOrderLineId;

    public DateOnly RequestedDate { get; } = requestedDate;

    public DateOnly ConfirmedDate { get; } = confirmedDate;

    public int DelayDays { get; } = confirmedDate.DayNumber - requestedDate.DayNumber;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
