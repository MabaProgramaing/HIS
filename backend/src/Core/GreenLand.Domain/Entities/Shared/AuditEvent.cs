namespace GreenLand.Domain.Entities.Shared;

/// <summary>
/// An immutable, append-only security/audit record. Deliberately NOT an AuditableEntity: audit
/// rows are never updated or soft-deleted, so they carry none of that mutability machinery.
/// Written only through IAuditService, on its own DbContext instance, so a write survives even
/// when the surrounding business transaction rolls back (see LoginCommandHandler/ISkipTransaction
/// for why that distinction matters — an audit trail that disappears on failure is useless).
/// </summary>
public sealed class AuditEvent
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredAt { get; private init; }

    public string EventType { get; private init; } = null!;

    public Guid? ActorUserId { get; private init; }

    public string? ActorUsername { get; private init; }

    public Guid? SubjectUserId { get; private init; }

    public string Result { get; private init; } = null!;

    public string? IpAddress { get; private init; }

    /// <summary>
    /// The session the actor was working in — <c>RefreshToken.FamilyId</c>, carried as the JWT's
    /// <c>sid</c> claim (HIS-153).
    ///
    /// <para>
    /// Distinct from <see cref="ActorUserId"/> and worth its own column: an investigation asking
    /// "was this one person working, or someone using their token from somewhere else" cannot be
    /// answered by the user id, and revoking a session is the action that follows the answer.
    /// </para>
    /// </summary>
    public Guid? SessionId { get; private init; }

    public string? Metadata { get; private init; }

    public Guid? PatientId { get; private init; }

    public string? EntityType { get; private init; }

    public Guid? EntityId { get; private init; }

    public string? Facility { get; private init; }

    private AuditEvent()
    {
    }

    public static AuditEvent Create(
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
        Guid? sessionId = null)
    {
        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.", nameof(eventType));

        if (string.IsNullOrWhiteSpace(result))
            throw new ArgumentException("Result is required.", nameof(result));

        return new AuditEvent
        {
            OccurredAt = DateTimeOffset.UtcNow,
            EventType = eventType,
            ActorUserId = actorUserId,
            ActorUsername = actorUsername,
            SubjectUserId = subjectUserId,
            Result = result,
            IpAddress = ipAddress,
            Metadata = metadata,
            PatientId = patientId,
            EntityType = entityType,
            EntityId = entityId,
            Facility = facility,
            SessionId = sessionId,
        };
    }
}
