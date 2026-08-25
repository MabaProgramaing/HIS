namespace GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;

public sealed record PerformanceReviewDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid CycleId,
    string CycleName,
    Guid ReviewerId,
    string ReviewerName,
    string ReviewType,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Status,
    decimal? GoalsScore,
    decimal? CompetenciesScore,
    decimal? BehaviorScore,
    decimal? AttendanceScore,
    decimal? OverallScore,
    string? ManagerComments,
    string? EmployeeComments,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset CreatedAt);
