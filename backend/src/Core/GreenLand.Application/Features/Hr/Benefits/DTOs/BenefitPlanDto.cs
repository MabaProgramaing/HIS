namespace GreenLand.Application.Features.Hr.Benefits.DTOs;

public sealed record BenefitPlanDto(
    Guid Id, string Code, string Name, string PlanType, decimal EmployerCost, decimal EmployeeCost,
    string? Description, bool AllowsDependents, bool IsActive);
