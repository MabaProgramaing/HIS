namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Writes append-only security/audit events on their own DbContext instance, independent of the
/// caller's ambient transaction — a record must survive even when the operation it describes
/// ultimately fails and rolls back (a failed login attempt is exactly the kind of event that must
/// stay auditable).
///
/// <para>
/// <b>Origin and session fill themselves (HIS-153).</b> Leave <paramref name="ipAddress"/> and
/// <paramref name="sessionId"/> alone and the implementation takes them from
/// <c>ICurrentUserService</c> for the request in flight. That is deliberate rather than convenient:
/// before this, the column existed and <b>five of forty files filled it</b> — four logins and a CSV
/// export — so the audit trail could say where a spreadsheet download came from and not where a
/// patient's chart was opened from. Forty call sites were never going to be kept in step by
/// remembering, and the next one added would have had the same hole.
/// </para>
///
/// <para>
/// An argument passed explicitly still wins, which is what keeps the four authentication handlers
/// correct: they record the address of an attempt that has <em>no</em> authenticated user yet, so
/// the ambient value would be the right address for the wrong reason at best.
/// </para>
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
        Guid? sessionId = null,
        CancellationToken cancellationToken = default);
}
