using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class CriticalLabResultAcknowledgedDomainEvent(Guid laboratoryResultId, Guid patientId, string testName) : IDomainEvent
{
    public Guid LaboratoryResultId { get; } = laboratoryResultId;

    public Guid PatientId { get; } = patientId;

    public string TestName { get; } = testName;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
