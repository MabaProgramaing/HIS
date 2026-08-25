namespace GreenLand.Application.Features.Hr.CareerDevelopment.DTOs;

public sealed record CareerDevelopmentGapAnalysisDto(
    Guid EmployeeId,
    Guid TargetPositionId,
    IReadOnlyList<CompetencyGapDto> Competencies);
