namespace GreenLand.Application.Features.Hr.Goals.DTOs;

public sealed record GoalProgressUpdateDto(
    Guid Id,
    Guid GoalId,
    decimal ProgressPercent,
    string? Evidence,
    Guid UpdatedById,
    string UpdatedByName,
    DateTimeOffset RecordedAt);
