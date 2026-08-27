using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ClinicalNoteSignedDomainEvent(
    Guid clinicalNoteId, Guid patientId, Guid encounterId, ClinicalNoteType noteType, DateTimeOffset signedAt) : IDomainEvent
{
    public Guid ClinicalNoteId { get; } = clinicalNoteId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public ClinicalNoteType NoteType { get; } = noteType;

    public DateTimeOffset SignedAt { get; } = signedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
