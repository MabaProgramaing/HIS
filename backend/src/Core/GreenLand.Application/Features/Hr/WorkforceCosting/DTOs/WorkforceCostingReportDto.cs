namespace GreenLand.Application.Features.Hr.WorkforceCosting.DTOs;

/// <summary>One department/cost-center's cost breakdown for the period (spec §89). Every figure sums a
/// real entity already captured elsewhere in this build -- see the handler's doc comment for exactly which
/// one backs each column, and why <see cref="RecruitmentCost"/> is always null.</summary>
public sealed record WorkforceCostingRowDto(
    Guid OrgUnitId,
    string OrgUnitName,
    Guid? CostCenterId,
    string? CostCenterName,
    decimal SalaryCost,
    decimal OvertimeCost,
    decimal AllowanceCost,
    decimal InsuranceCost,
    decimal EmployerContributionCost,
    decimal BenefitCost,
    decimal TrainingCost,
    decimal? RecruitmentCost,
    decimal TotalCost);

public sealed record WorkforceCostingReportDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string RecruitmentCostNote,
    IReadOnlyList<WorkforceCostingRowDto> Rows);
