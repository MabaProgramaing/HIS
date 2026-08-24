namespace GreenLand.Application.Features.Hr.Applications.DTOs;

public sealed record ApplicationStageHistoryDto(
    Guid Id, Guid ApplicationId, string? FromStage, string ToStage, DateTimeOffset ChangedAt, string? ChangedBy, string? Notes);
