using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ClinicalDocumentUploadedDomainEvent(Guid documentId, Guid patientId, ClinicalDocumentType documentType, string fileName) : IDomainEvent
{
    public Guid DocumentId { get; } = documentId;

    public Guid PatientId { get; } = patientId;

    public ClinicalDocumentType DocumentType { get; } = documentType;

    public string FileName { get; } = fileName;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
