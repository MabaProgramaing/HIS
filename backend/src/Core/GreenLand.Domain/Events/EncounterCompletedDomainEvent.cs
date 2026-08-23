using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class EncounterCompletedDomainEvent(
    Guid encounterId,
    Guid patientId,
    DateTimeOffset endedAt,
    EncounterDispositionType? disposition = null,
    string? dispositionNotes = null) : IDomainEvent
{
    public Guid EncounterId { get; } = encounterId;

    public Guid PatientId { get; } = patientId;

    public DateTimeOffset EndedAt { get; } = endedAt;

    public EncounterDispositionType? Disposition { get; } = disposition;

    public string? DispositionNotes { get; } = dispositionNotes;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
