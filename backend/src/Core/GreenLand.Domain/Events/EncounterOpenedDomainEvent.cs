using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class EncounterOpenedDomainEvent(
    Guid encounterId, Guid patientId, EncounterType encounterType, string reason, DateTimeOffset startedAt) : IDomainEvent
{
    public Guid EncounterId { get; } = encounterId;

    public Guid PatientId { get; } = patientId;

    public EncounterType EncounterType { get; } = encounterType;

    public string Reason { get; } = reason;

    public DateTimeOffset StartedAt { get; } = startedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
