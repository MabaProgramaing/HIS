using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class ImagingStudyReportedDomainEvent(Guid imagingStudyId, Guid patientId, string bodyPart) : IDomainEvent
{
    public Guid ImagingStudyId { get; } = imagingStudyId;

    public Guid PatientId { get; } = patientId;

    public string BodyPart { get; } = bodyPart;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
