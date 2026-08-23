using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class DiagnosisStatusChangedDomainEvent(
    Guid diagnosisId, Guid patientId, Guid encounterId, DiagnosisStatus previousStatus, DiagnosisStatus newStatus) : IDomainEvent
{
    public Guid DiagnosisId { get; } = diagnosisId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public DiagnosisStatus PreviousStatus { get; } = previousStatus;

    public DiagnosisStatus NewStatus { get; } = newStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
