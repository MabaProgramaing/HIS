using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Events;

public sealed class ClinicalAlertRaisedDomainEvent(Guid alertId, Guid patientId, ClinicalAlertType alertType, ClinicalAlertSeverity severity, string message)
    : IDomainEvent
{
    public Guid AlertId { get; } = alertId;

    public Guid PatientId { get; } = patientId;

    public ClinicalAlertType AlertType { get; } = alertType;

    public ClinicalAlertSeverity Severity { get; } = severity;

    public string Message { get; } = message;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
