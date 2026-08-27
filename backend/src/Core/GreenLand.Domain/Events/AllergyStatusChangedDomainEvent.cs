using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class AllergyStatusChangedDomainEvent(Guid allergyId, Guid patientId, AllergyStatus previousStatus, AllergyStatus newStatus) : IDomainEvent
{
    public Guid AllergyId { get; } = allergyId;

    public Guid PatientId { get; } = patientId;

    public AllergyStatus PreviousStatus { get; } = previousStatus;

    public AllergyStatus NewStatus { get; } = newStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
