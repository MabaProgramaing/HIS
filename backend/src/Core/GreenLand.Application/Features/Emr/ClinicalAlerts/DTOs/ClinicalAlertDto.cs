namespace GreenLand.Application.Features.Emr.ClinicalAlerts.DTOs;

public sealed record ClinicalAlertDto(
    Guid Id,
    Guid PatientId,
    string AlertType,
    string Severity,
    string Message,
    string? Recommendation,
    string Source,
    int RuleVersion,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    string Status,
    DateTimeOffset? ExpiresAt,
    Guid? AcknowledgedBy,
    DateTimeOffset? AcknowledgedAt,
    Guid? OverriddenBy,
    DateTimeOffset? OverriddenAt,
    string? OverrideReason,
    DateTimeOffset CreatedAt,
    Guid? OverrideReasonItemId = null);
