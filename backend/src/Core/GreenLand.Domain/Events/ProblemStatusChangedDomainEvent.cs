using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ProblemStatusChangedDomainEvent(
    Guid problemId, Guid patientId, ProblemStatus previousStatus, ProblemStatus newStatus) : IDomainEvent
{
    public Guid ProblemId { get; } = problemId;

    public Guid PatientId { get; } = patientId;

    public ProblemStatus PreviousStatus { get; } = previousStatus;

    public ProblemStatus NewStatus { get; } = newStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
