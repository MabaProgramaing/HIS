namespace GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;

public sealed record PerformanceReviewCycleDto(
    Guid Id,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    decimal GoalsWeight,
    decimal CompetenciesWeight,
    decimal BehaviorWeight,
    decimal AttendanceWeight,
    DateTimeOffset CreatedAt);
