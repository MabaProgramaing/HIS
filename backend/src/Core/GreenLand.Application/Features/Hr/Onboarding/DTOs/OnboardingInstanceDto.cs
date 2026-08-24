namespace GreenLand.Application.Features.Hr.Onboarding.DTOs;

public sealed record OnboardingInstanceDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string EmployeeNumber,
    Guid TemplateId,
    string TemplateName,
    DateOnly StartedOn,
    string Status,
    DateTimeOffset? CompletedAt,
    bool AllMandatoryTasksComplete,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OnboardingTaskInstanceDto> Tasks);
