using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class WoundAssessmentRecordedDomainEvent(Guid woundAssessmentId, Guid patientId, string location) : IDomainEvent
{
    public Guid WoundAssessmentId { get; } = woundAssessmentId;

    public Guid PatientId { get; } = patientId;

    public string Location { get; } = location;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
