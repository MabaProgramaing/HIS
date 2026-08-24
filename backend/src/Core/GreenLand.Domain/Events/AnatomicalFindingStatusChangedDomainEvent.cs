using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class AnatomicalFindingStatusChangedDomainEvent(
    Guid findingId, Guid patientId, FindingClinicalStatus previousStatus, FindingClinicalStatus newStatus) : IDomainEvent
{
    public Guid FindingId { get; } = findingId;

    public Guid PatientId { get; } = patientId;

    public FindingClinicalStatus PreviousStatus { get; } = previousStatus;

    public FindingClinicalStatus NewStatus { get; } = newStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
