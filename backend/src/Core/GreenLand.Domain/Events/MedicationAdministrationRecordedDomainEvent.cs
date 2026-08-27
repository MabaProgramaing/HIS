using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class MedicationAdministrationRecordedDomainEvent(Guid administrationId, Guid patientId, string medicationName, MedicationAdministrationStatus status) : IDomainEvent
{
    public Guid AdministrationId { get; } = administrationId;

    public Guid PatientId { get; } = patientId;

    public string MedicationName { get; } = medicationName;

    public MedicationAdministrationStatus Status { get; } = status;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
