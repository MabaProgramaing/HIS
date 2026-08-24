namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.DTOs;

public sealed record PerformanceImprovementPlanDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid ManagerId,
    string ManagerName,
    Guid? HrRepresentativeId,
    string? HrRepresentativeName,
    string Issue,
    string ExpectedImprovement,
    string? SupportProvided,
    DateOnly StartDate,
    DateOnly EndDate,
    string Outcome,
    DateTimeOffset? ClosedAt,
    string? ClosureNotes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PipObjectiveDto> Objectives);
