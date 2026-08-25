namespace GreenLand.Application.Features.Hr.SuccessionPlanning.DTOs;

public sealed record SuccessionCandidateDto(
    Guid Id,
    Guid PlanId,
    Guid PositionId,
    string PositionCode,
    Guid EmployeeId,
    string EmployeeName,
    string ReadinessLevel,
    string PotentialRating,
    string RetentionRisk,
    string? DevelopmentNeeds,
    DateTimeOffset CreatedAt);
