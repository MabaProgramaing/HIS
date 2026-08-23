using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class EncounterCancelledDomainEvent(Guid encounterId, Guid patientId, string reason) : IDomainEvent
{
    public Guid EncounterId { get; } = encounterId;

    public Guid PatientId { get; } = patientId;

    public string Reason { get; } = reason;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
