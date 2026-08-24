using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ImagingStudyRecordedDomainEvent(Guid imagingStudyId, Guid patientId, ImagingModality modality, string bodyPart) : IDomainEvent
{
    public Guid ImagingStudyId { get; } = imagingStudyId;

    public Guid PatientId { get; } = patientId;

    public ImagingModality Modality { get; } = modality;

    public string BodyPart { get; } = bodyPart;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
