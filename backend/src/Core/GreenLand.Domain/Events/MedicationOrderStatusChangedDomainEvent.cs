using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class MedicationOrderStatusChangedDomainEvent(Guid medicationOrderId, Guid patientId, MedicationOrderStatus previousStatus, MedicationOrderStatus newStatus)
    : IDomainEvent
{
    public Guid MedicationOrderId { get; } = medicationOrderId;

    public Guid PatientId { get; } = patientId;

    public MedicationOrderStatus PreviousStatus { get; } = previousStatus;

    public MedicationOrderStatus NewStatus { get; } = newStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
