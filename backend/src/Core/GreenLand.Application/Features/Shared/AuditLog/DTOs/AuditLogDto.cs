namespace GreenLand.Application.Features.Shared.AuditLog.DTOs;

public sealed record AuditLogDto(
    Guid Id,
    DateTimeOffset OccurredAtUtc,
    Guid? UserId,
    string? UserName,
    string Action,
    string? EntityName,
    string? EntityId,
    string Summary,
    string? OldValueJson,
    string? NewValueJson);
