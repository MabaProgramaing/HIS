namespace GreenLand.Application.Common.Constants;

/// <summary>
/// Clinical (not identity/auth) audit event vocabulary, written via IAuditService's new
/// PatientId/EntityType/EntityId/Facility fields (spec §86). Separate from AuditEventTypes, which
/// stays auth/identity-only -- same split as ClinicalTimelineEventTypes vs AuditEventTypes
/// (Decision #2b), just within the audit trail rather than between it and the clinical timeline.
/// </summary>
public static class ClinicalAuditEventTypes
{
    public const string PatientChartViewed = "emr.patient.chart_viewed";
    public const string SensitivePatientChartAccessed = "emr.patient.sensitive_chart_accessed";
    public const string BreakGlassAccessRequested = "emr.patient.break_glass_access_requested";
}
