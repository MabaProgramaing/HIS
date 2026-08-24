using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ClinicalAlertRespondedDomainEvent(Guid alertId, Guid patientId, ClinicalAlertStatus status, string? overrideReason) : IDomainEvent
{
    public Guid AlertId { get; } = alertId;

    public Guid PatientId { get; } = patientId;

    public ClinicalAlertStatus Status { get; } = status;

    public string? OverrideReason { get; } = overrideReason;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
