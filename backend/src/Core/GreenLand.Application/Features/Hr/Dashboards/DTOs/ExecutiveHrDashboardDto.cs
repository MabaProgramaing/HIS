namespace GreenLand.Application.Features.Hr.Dashboards.DTOs;

/// <summary>The Executive HR Dashboard (spec §116) -- one organization-wide (optionally facility-scoped)
/// snapshot for the requested period. See <see cref="Queries.GetExecutiveHrDashboard.GetExecutiveHrDashboardQueryHandler"/>
/// for exactly how each figure is derived and which existing calculator it reuses.</summary>
public sealed record ExecutiveHrDashboardDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    int Headcount,
    decimal Fte,
    decimal? VacancyRatePercent,
    decimal? TurnoverRatePercent,
    decimal? RetentionRatePercent,
    decimal? AbsenteeismRatePercent,
    decimal OvertimeHours,
    decimal OvertimeCost,
    decimal LaborCost,
    decimal PayrollCost,
    int OpenRequisitionCount,
    decimal? TrainingCompliancePercent,
    decimal? AveragePerformanceRating,
    decimal? CredentialCompliancePercent);
