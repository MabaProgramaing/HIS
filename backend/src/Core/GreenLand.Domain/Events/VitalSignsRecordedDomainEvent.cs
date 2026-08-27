using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class VitalSignsRecordedDomainEvent(Guid vitalSignsId, Guid patientId, Guid encounterId) : IDomainEvent
{
    public Guid VitalSignsId { get; } = vitalSignsId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
