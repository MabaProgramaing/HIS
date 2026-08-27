using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class TriageRecordedDomainEvent(Guid triageAssessmentId, Guid patientId, int acuityLevel) : IDomainEvent
{
    public Guid TriageAssessmentId { get; } = triageAssessmentId;

    public Guid PatientId { get; } = patientId;

    public int AcuityLevel { get; } = acuityLevel;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
