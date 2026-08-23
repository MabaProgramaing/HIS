using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class EncounterCompletedDomainEvent(Guid encounterId, Guid patientId, DateTimeOffset endedAt) : IDomainEvent
{
    public Guid EncounterId { get; } = encounterId;

    public Guid PatientId { get; } = patientId;

    public DateTimeOffset EndedAt { get; } = endedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
