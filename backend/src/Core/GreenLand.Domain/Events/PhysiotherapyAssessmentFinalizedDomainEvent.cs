using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class PhysiotherapyAssessmentFinalizedDomainEvent(
    Guid assessmentId, Guid patientId, PhysiotherapyAssessmentKind kind, Guid? encounterId) : IDomainEvent
{
    public Guid AssessmentId { get; } = assessmentId;

    public Guid PatientId { get; } = patientId;

    public PhysiotherapyAssessmentKind Kind { get; } = kind;

    public Guid? EncounterId { get; } = encounterId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
