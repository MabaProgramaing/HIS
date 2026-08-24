using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class ClinicalDocumentVerifiedDomainEvent(Guid documentId, Guid patientId) : IDomainEvent
{
    public Guid DocumentId { get; } = documentId;

    public Guid PatientId { get; } = patientId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
