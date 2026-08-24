namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.DTOs;

public sealed record PipObjectiveDto(
    Guid Id,
    Guid PlanId,
    string Description,
    DateOnly TargetDate,
    string Status,
    DateTimeOffset? CompletedAt);
