using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

public sealed record RecordedAuditEvent(
    string EventType, string Result, Guid? ActorUserId, string? ActorUsername, Guid? SubjectUserId, string? Metadata,
    Guid? PatientId, string? EntityType, Guid? EntityId, string? Facility);

/// <summary>Records every call for assertions instead of writing anywhere -- these tests care that the right audit events fired, not where they land.</summary>
public sealed class FakeAuditService : IAuditService
{
    public List<RecordedAuditEvent> Events { get; } = [];

    public Task RecordAsync(
        string eventType, string result, Guid? actorUserId = null, string? actorUsername = null,
        Guid? subjectUserId = null, string? ipAddress = null, string? metadata = null,
        Guid? patientId = null, string? entityType = null, Guid? entityId = null, string? facility = null,
        CancellationToken cancellationToken = default)
    {
        Events.Add(new RecordedAuditEvent(eventType, result, actorUserId, actorUsername, subjectUserId, metadata, patientId, entityType, entityId, facility));
        return Task.CompletedTask;
    }
}
