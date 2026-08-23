using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

public sealed class MedicationOrderPrescribedDomainEvent(Guid medicationOrderId, Guid patientId, Guid encounterId, string medicationName) : IDomainEvent
{
    public Guid MedicationOrderId { get; } = medicationOrderId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public string MedicationName { get; } = medicationName;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
