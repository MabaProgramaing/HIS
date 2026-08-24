namespace GreenLand.Application.Features.Hr.SuccessionPlanning.DTOs;

public sealed record SuccessionPlanDto(
    Guid Id,
    Guid PositionId,
    string PositionCode,
    Guid? CurrentHolderEmployeeId,
    string? CurrentHolderName,
    string RiskOfVacancy,
    string? Notes,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SuccessionCandidateDto> Candidates);
