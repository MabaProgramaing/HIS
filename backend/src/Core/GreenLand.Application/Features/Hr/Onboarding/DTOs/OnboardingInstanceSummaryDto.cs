namespace GreenLand.Application.Features.Hr.Onboarding.DTOs;

public sealed record OnboardingInstanceSummaryDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    Guid TemplateId,
    string TemplateName,
    DateOnly StartedOn,
    string Status,
    DateTimeOffset? CompletedAt,
    int TotalTaskCount,
    int CompletedTaskCount,
    DateTimeOffset CreatedAt);
