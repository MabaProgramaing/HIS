using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ImmunizationRecordedDomainEvent(Guid immunizationId, Guid patientId, string vaccineName) : IDomainEvent
{
    public Guid ImmunizationId { get; } = immunizationId;

    public Guid PatientId { get; } = patientId;

    public string VaccineName { get; } = vaccineName;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
