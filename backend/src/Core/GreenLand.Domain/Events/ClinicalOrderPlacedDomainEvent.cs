using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ClinicalOrderPlacedDomainEvent(Guid orderId, Guid patientId, Guid encounterId, OrderType orderType) : IDomainEvent
{
    public Guid OrderId { get; } = orderId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public OrderType OrderType { get; } = orderType;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
