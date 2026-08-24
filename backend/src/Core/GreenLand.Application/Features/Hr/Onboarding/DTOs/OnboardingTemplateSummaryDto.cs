namespace GreenLand.Application.Features.Hr.Onboarding.DTOs;

public sealed record OnboardingTemplateSummaryDto(
    Guid Id,
    string Name,
    string? Description,
    Guid? JobId,
    string? JobName,
    string? EmployeeType,
    Guid? OrgUnitId,
    string? OrgUnitName,
    Guid? FacilityId,
    string? FacilityName,
    bool IsActive,
    int TaskCount,
    DateTimeOffset CreatedAt);
