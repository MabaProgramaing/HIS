using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class LaboratoryResultRecordedDomainEvent(Guid laboratoryResultId, Guid patientId, string testName, bool criticalFlag) : IDomainEvent
{
    public Guid LaboratoryResultId { get; } = laboratoryResultId;

    public Guid PatientId { get; } = patientId;

    public string TestName { get; } = testName;

    public bool CriticalFlag { get; } = criticalFlag;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
