using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class LaborStartedDomainEvent(Guid laborRecordId, Guid patientId, Guid pregnancyRecordId, DateTimeOffset startedAt) : IDomainEvent
{
    public Guid LaborRecordId { get; } = laborRecordId;

    public Guid PatientId { get; } = patientId;

    public Guid PregnancyRecordId { get; } = pregnancyRecordId;

    public DateTimeOffset StartedAt { get; } = startedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

public sealed class DeliveryRecordedDomainEvent(Guid deliveryRecordId, Guid patientId, Guid pregnancyRecordId, DateTimeOffset deliveredAt, DeliveryMode mode) : IDomainEvent
{
    public Guid DeliveryRecordId { get; } = deliveryRecordId;

    public Guid PatientId { get; } = patientId;

    public Guid PregnancyRecordId { get; } = pregnancyRecordId;

    public DateTimeOffset DeliveredAt { get; } = deliveredAt;

    public DeliveryMode Mode { get; } = mode;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
