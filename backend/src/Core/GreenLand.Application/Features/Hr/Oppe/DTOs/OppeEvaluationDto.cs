namespace GreenLand.Application.Features.Hr.Oppe.DTOs;

public sealed record OppeEvaluationDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Status,
    string? OverallResult,
    Guid? ReviewerId,
    string? ReviewerName,
    DateTimeOffset? ReviewedAt,
    string? MetricsSummary,
    string? Notes,
    DateTimeOffset CreatedAt);
