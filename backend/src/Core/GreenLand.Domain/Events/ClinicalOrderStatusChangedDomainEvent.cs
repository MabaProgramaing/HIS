using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ClinicalOrderStatusChangedDomainEvent(Guid orderId, Guid patientId, OrderStatus previousStatus, OrderStatus newStatus) : IDomainEvent
{
    public Guid OrderId { get; } = orderId;

    public Guid PatientId { get; } = patientId;

    public OrderStatus PreviousStatus { get; } = previousStatus;

    public OrderStatus NewStatus { get; } = newStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
