namespace GreenLand.Application.Features.Hr.Goals.DTOs;

public sealed record PerformanceGoalDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid CycleId,
    string Level,
    string Description,
    string Measurement,
    string Target,
    string? Baseline,
    decimal Weight,
    DateOnly DueDate,
    string Status,
    decimal ProgressPercent,
    string? LatestEvidence,
    decimal? ManagerRating,
    decimal? EmployeeRating,
    DateTimeOffset CreatedAt);
