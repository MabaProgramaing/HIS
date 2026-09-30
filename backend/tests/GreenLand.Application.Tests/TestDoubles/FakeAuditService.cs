using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

public sealed record RecordedAuditEvent(
    string EventType, string Result, Guid? ActorUserId, string? ActorUsername, Guid? SubjectUserId, string? Metadata,
    Guid? PatientId, string? EntityType, Guid? EntityId, string? Facility, string? IpAddress = null, Guid? SessionId = null);

/// <summary>Records every call for assertions instead of writing anywhere -- these tests care that the right audit events fired, not where they land.</summary>
public sealed class FakeAuditService : IAuditService
{
    public List<RecordedAuditEvent> Events { get; } = [];

    public Task RecordAsync(
        string eventType, string result, Guid? actorUserId = null, string? actorUsername = null,
        Guid? subjectUserId = null, string? ipAddress = null, string? metadata = null,
        Guid? patientId = null, string? entityType = null, Guid? entityId = null, string? facility = null,
        Guid? sessionId = null, CancellationToken cancellationToken = default)
    {
        // Recorded verbatim. This fake deliberately does NOT fall back to an ambient user the way the
        // real AuditService does (HIS-153): a test asserting that origin reaches a row should be
        // asserting the real service's behaviour, not this one's imitation of it.
        Events.Add(new RecordedAuditEvent(
            eventType, result, actorUserId, actorUsername, subjectUserId, metadata, patientId, entityType, entityId,
            facility, ipAddress, sessionId));
        return Task.CompletedTask;
    }
}
