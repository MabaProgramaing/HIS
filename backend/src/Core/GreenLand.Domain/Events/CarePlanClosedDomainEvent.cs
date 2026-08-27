using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class CarePlanClosedDomainEvent(Guid carePlanId, Guid patientId, CarePlanStatus status) : IDomainEvent
{
    public Guid CarePlanId { get; } = carePlanId;

    public Guid PatientId { get; } = patientId;

    public CarePlanStatus Status { get; } = status;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
