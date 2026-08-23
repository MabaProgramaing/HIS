using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class PatientDemographicsUpdatedDomainEvent(Guid patientId) : IDomainEvent
{
    public Guid PatientId { get; } = patientId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
