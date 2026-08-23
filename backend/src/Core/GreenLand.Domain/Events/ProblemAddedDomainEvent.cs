using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class ProblemAddedDomainEvent(Guid problemId, Guid patientId, string description) : IDomainEvent
{
    public Guid ProblemId { get; } = problemId;

    public Guid PatientId { get; } = patientId;

    public string Description { get; } = description;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
