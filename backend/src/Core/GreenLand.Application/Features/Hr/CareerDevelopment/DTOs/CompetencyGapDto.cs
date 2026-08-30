namespace GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;

public sealed record CompetencyGapDto(
    Guid CompetencyId,
    string CompetencyName,
    bool IsMandatory,
    string EmployeeStatus,
    string RequiredLevel,
    string? AchievedLevel,
    bool IsGap);
