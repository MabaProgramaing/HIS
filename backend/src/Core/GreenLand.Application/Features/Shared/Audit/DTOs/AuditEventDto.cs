namespace GreenLand.Application.Features.Shared.Audit.DTOs;

public sealed record AuditEventDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string EventType,
    Guid? ActorUserId,
    string? ActorUsername,
    Guid? SubjectUserId,
    string Result,
    string? IpAddress,
    string? Metadata);
