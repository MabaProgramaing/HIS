using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ClinicalNoteAmendedDomainEvent(
    Guid clinicalNoteId, Guid patientId, Guid encounterId, ClinicalNoteAmendmentType amendmentType) : IDomainEvent
{
    public Guid ClinicalNoteId { get; } = clinicalNoteId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public ClinicalNoteAmendmentType AmendmentType { get; } = amendmentType;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
