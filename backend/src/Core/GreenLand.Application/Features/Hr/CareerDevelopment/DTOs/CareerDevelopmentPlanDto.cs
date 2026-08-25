namespace GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;

public sealed record CareerDevelopmentPlanDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string CareerGoal,
    Guid? TargetPositionId,
    string Status,
    string? Notes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<DevelopmentActivityDto> Activities);
