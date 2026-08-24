namespace GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;

public sealed record DevelopmentActivityDto(
    Guid Id,
    Guid PlanId,
    string Description,
    Guid? TrainingCourseId,
    DateOnly TargetDate,
    string Status,
    DateTimeOffset? CompletedAt,
    DateTimeOffset CreatedAt);
