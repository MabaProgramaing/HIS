namespace GreenLand.Domain.Entities.Shared;

/// <summary>
/// An immutable, cross-entity "who did what when" activity record, written automatically by
/// AuditLoggingBehavior for any MediatR command that implements IAuditableAction. This is
/// deliberately distinct from AuditEvent: AuditEvent is a hand-written security/auth trail (login,
/// MFA, session, break-glass access) recorded explicitly by handlers via IAuditService on its own
/// DbContext instance so it survives a rolled-back business transaction. AuditLog is the opposite by
/// design -- a generic business-activity log populated automatically by the pipeline, written inside
/// the SAME transaction as the command it describes, so a row exists if and only if the command it
/// records actually committed.
/// Not an AuditableEntity: like AuditEvent, an audit record of its own actions is never itself
/// updated or soft-deleted.
/// </summary>
public sealed class AuditLog
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredAtUtc { get; private init; }

    public Guid? UserId { get; private init; }

    public string? UserName { get; private init; }

    public string Action { get; private init; } = null!;

    public string? EntityName { get; private init; }

    public string? EntityId { get; private init; }

    public string Summary { get; private init; } = null!;

    public string? OldValueJson { get; private init; }

    public string? NewValueJson { get; private init; }

    private AuditLog()
    {
    }

    public static AuditLog Create(
        Guid? userId,
        string? userName,
        string action,
        string summary,
        string? entityName = null,
        string? entityId = null,
        string? oldValueJson = null,
        string? newValueJson = null)
    {
        if (string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("Action is required.", nameof(action));

        if (string.IsNullOrWhiteSpace(summary))
            throw new ArgumentException("Summary is required.", nameof(summary));

        return new AuditLog
        {
            OccurredAtUtc = DateTimeOffset.UtcNow,
            UserId = userId,
            UserName = userName,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Summary = summary,
            OldValueJson = oldValueJson,
            NewValueJson = newValueJson,
        };
    }
}
