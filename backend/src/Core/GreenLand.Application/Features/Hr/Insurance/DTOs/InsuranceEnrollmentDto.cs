namespace GreenLand.Application.Features.Hr.Insurance.DTOs;

public sealed record InsuranceEnrollmentDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid InsurancePlanId,
    string PlanName,
    string ProviderName,
    string CoverageType,
    DateOnly StartDate,
    DateOnly? EndDate,
    decimal EmployeeContribution,
    decimal EmployerContribution,
    string? CardNumber,
    string Status,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    string? RejectionReason,
    string? TerminationReason,
    IReadOnlyList<string> DependentNames,
    DateTimeOffset CreatedAt);
