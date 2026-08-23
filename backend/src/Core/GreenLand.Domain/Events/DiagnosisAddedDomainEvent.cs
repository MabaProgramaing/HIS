using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class DiagnosisAddedDomainEvent(
    Guid diagnosisId, Guid patientId, Guid encounterId, string display, DiagnosisType diagnosisType) : IDomainEvent
{
    public Guid DiagnosisId { get; } = diagnosisId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public string Display { get; } = display;

    public DiagnosisType DiagnosisType { get; } = diagnosisType;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
