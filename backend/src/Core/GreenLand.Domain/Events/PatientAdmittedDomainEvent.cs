using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class PatientAdmittedDomainEvent(Guid admissionId, Guid patientId, Guid wardId) : IDomainEvent
{
    public Guid AdmissionId { get; } = admissionId;

    public Guid PatientId { get; } = patientId;

    public Guid WardId { get; } = wardId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
