namespace GreenLand.Application.Features.Hr.PromotionsTransfers.DTOs;

public sealed record PromotionHistoryDto(
    Guid AssignmentId,
    Guid EmployeeId,
    string EmployeeName,
    Guid PositionId,
    string PositionCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string? Reason,
    DateTimeOffset CreatedAt);
