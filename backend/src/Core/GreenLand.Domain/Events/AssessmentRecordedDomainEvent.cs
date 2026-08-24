using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class AssessmentRecordedDomainEvent(Guid assessmentId, Guid patientId, string assessmentType) : IDomainEvent
{
    public Guid AssessmentId { get; } = assessmentId;

    public Guid PatientId { get; } = patientId;

    public string AssessmentType { get; } = assessmentType;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
