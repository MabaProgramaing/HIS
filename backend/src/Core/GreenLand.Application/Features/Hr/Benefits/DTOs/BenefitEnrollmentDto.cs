namespace GreenLand.Application.Features.Hr.Benefits.DTOs;

public sealed record BenefitEnrollmentDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid BenefitPlanId,
    string BenefitPlanName,
    Guid? DependentId,
    string? DependentName,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    decimal? EmployerCostOverride,
    decimal? EmployeeCostOverride,
    string Status,
    string? TerminationReason,
    DateTimeOffset CreatedAt);
