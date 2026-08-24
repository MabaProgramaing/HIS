namespace GreenLand.Application.Features.Hr.CompensationManagement.DTOs;

public sealed record CompensationChangeRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string ChangeType,
    decimal CurrentSalary,
    decimal ProposedSalary,
    DateOnly EffectiveDate,
    string? Justification,
    decimal? PerformanceScore,
    decimal? DepartmentBudgetAmount,
    string Status,
    string? CurrentStage,
    string? RejectionReason,
    string? CancelledReason,
    Guid? ResultingContractId,
    DateTimeOffset CreatedAt);
