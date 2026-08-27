using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// A system-generated clinical decision-support alert (spec §61/§62). No public API creates one
/// directly -- only the rule-evaluation domain-event handlers in Features/Emr/ClinicalAlerts/
/// EventHandlers/ call Create, reacting to existing domain events (e.g. a medication being
/// prescribed) the same way every timeline-event handler already reacts to events rather than
/// being invoked directly. This keeps every rule reviewable source code, satisfying spec §62's
/// "no hidden clinical automation" -- nobody can inject a fake alert through the API.
/// </summary>
public sealed class ClinicalAlert : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public ClinicalAlertType AlertType { get; private set; }

    public ClinicalAlertSeverity Severity { get; private set; }

    public string Message { get; private set; } = null!;

    public string? Recommendation { get; private set; }

    public string Source { get; private set; } = null!;

    public int RuleVersion { get; private set; }

    public string? RelatedEntityType { get; private set; }

    public Guid? RelatedEntityId { get; private set; }

    public ClinicalAlertStatus Status { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public Guid? AcknowledgedBy { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public Guid? OverriddenBy { get; private set; }

    public DateTimeOffset? OverriddenAt { get; private set; }

    /// <summary>Coded override reason ("reason-alert-override" catalog, policy §16); <see cref="OverrideReason"/> keeps the text snapshot.</summary>
    public Guid? OverrideReasonItemId { get; private set; }

    public string? OverrideReason { get; private set; }

    private ClinicalAlert()
    {
    }

    public static ClinicalAlert Create(
        Guid patientId,
        ClinicalAlertType alertType,
        ClinicalAlertSeverity severity,
        string message,
        string source,
        int ruleVersion,
        string? recommendation = null,
        string? relatedEntityType = null,
        Guid? relatedEntityId = null,
        DateTimeOffset? expiresAt = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Message is required.", nameof(message));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Source is required.", nameof(source));

        var alert = new ClinicalAlert
        {
            PatientId = patientId,
            AlertType = alertType,
            Severity = severity,
            Message = message.Trim(),
            Recommendation = string.IsNullOrWhiteSpace(recommendation) ? null : recommendation.Trim(),
            Source = source.Trim(),
            RuleVersion = ruleVersion,
            RelatedEntityType = string.IsNullOrWhiteSpace(relatedEntityType) ? null : relatedEntityType.Trim(),
            RelatedEntityId = relatedEntityId,
            Status = ClinicalAlertStatus.Active,
            ExpiresAt = expiresAt,
        };

        alert.AddDomainEvent(new ClinicalAlertRaisedDomainEvent(alert.Id, alert.PatientId, alert.AlertType, alert.Severity, alert.Message));

        return alert;
    }

    public void Acknowledge(Guid acknowledgedBy, DateTimeOffset acknowledgedAt)
    {
        if (Status != ClinicalAlertStatus.Active)
            throw new InvalidOperationException($"Cannot acknowledge an alert in status '{Status}'.");

        Status = ClinicalAlertStatus.Acknowledged;
        AcknowledgedBy = acknowledgedBy;
        AcknowledgedAt = acknowledgedAt;

        AddDomainEvent(new ClinicalAlertRespondedDomainEvent(Id, PatientId, Status, null));
    }

    public void Override(Guid overriddenBy, DateTimeOffset overriddenAt, string reason, Guid? reasonItemId = null)
    {
        if (Status != ClinicalAlertStatus.Active)
            throw new InvalidOperationException($"Cannot override an alert in status '{Status}'.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("An override reason is required.", nameof(reason));

        Status = ClinicalAlertStatus.Overridden;
        OverriddenBy = overriddenBy;
        OverriddenAt = overriddenAt;
        OverrideReason = reason.Trim();
        OverrideReasonItemId = reasonItemId;

        AddDomainEvent(new ClinicalAlertRespondedDomainEvent(Id, PatientId, Status, OverrideReason));
    }
}
