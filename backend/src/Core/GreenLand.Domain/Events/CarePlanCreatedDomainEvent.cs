using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class CarePlanCreatedDomainEvent(Guid carePlanId, Guid patientId, string problemDescription) : IDomainEvent
{
    public Guid CarePlanId { get; } = carePlanId;

    public Guid PatientId { get; } = patientId;

    public string ProblemDescription { get; } = problemDescription;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
