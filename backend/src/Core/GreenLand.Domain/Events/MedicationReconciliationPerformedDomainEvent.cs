using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class MedicationReconciliationPerformedDomainEvent(
    Guid medicationReconciliationId, Guid patientId, MedicationTransitionType transitionType, MedicationReconciliationClassification classification)
    : IDomainEvent
{
    public Guid MedicationReconciliationId { get; } = medicationReconciliationId;

    public Guid PatientId { get; } = patientId;

    public MedicationTransitionType TransitionType { get; } = transitionType;

    public MedicationReconciliationClassification Classification { get; } = classification;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
