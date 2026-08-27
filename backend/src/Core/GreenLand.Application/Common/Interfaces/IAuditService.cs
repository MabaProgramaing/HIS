namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Writes append-only security/audit events on their own DbContext instance, independent of the
/// caller's ambient transaction — a record must survive even when the operation it describes
/// ultimately fails and rolls back (a failed login attempt is exactly the kind of event that must
/// stay auditable).
/// </summary>
public interface IAuditService
{
    Task RecordAsync(
        string eventType,
        string result,
        Guid? actorUserId = null,
        string? actorUsername = null,
        Guid? subjectUserId = null,
        string? ipAddress = null,
        string? metadata = null,
        Guid? patientId = null,
        string? entityType = null,
        Guid? entityId = null,
        string? facility = null,
        CancellationToken cancellationToken = default);
}
