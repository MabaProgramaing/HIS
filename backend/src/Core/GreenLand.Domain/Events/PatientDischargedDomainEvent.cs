using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class PatientDischargedDomainEvent(Guid admissionId, Guid patientId, EncounterDispositionType disposition) : IDomainEvent
{
    public Guid AdmissionId { get; } = admissionId;

    public Guid PatientId { get; } = patientId;

    public EncounterDispositionType Disposition { get; } = disposition;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
