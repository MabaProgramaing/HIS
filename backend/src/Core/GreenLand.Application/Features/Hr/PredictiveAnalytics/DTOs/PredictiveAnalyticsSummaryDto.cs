using GreenLand.Application.Features.Hr.WorkloadAssessments;

namespace GreenLand.Application.Features.Hr.PredictiveAnalytics.DTOs;

public sealed record TurnoverRiskEmployeeDto(
    Guid EmployeeId, string EmployeeName, string EmployeeNumber, string OrgUnitName, int TenureMonths, int RecentAbsenceDays, int RiskScore);

public sealed record PayrollAnomalyRowDto(
    Guid? CostCenterId, string CostCenterName, string LatestPayrollRunNumber, decimal LatestTotal, decimal TrailingAverage, decimal DeviationPercent);

/// <summary>
/// Predictive Analytics (spec §119, explicitly optional). Every figure here is a transparent, documented
/// rule-based/statistical computation over real historical data -- never a trained model -- per this build's
/// "AI recommendations must not automatically make sensitive employment decisions; human review must remain
/// available" mandate (spec §119). See
/// <see cref="Queries.GetPredictiveAnalyticsSummary.GetPredictiveAnalyticsSummaryQueryHandler"/> for each
/// formula. <see cref="DeferredCapabilities"/> lists the spec §119 bullets this build cannot honestly compute
/// (no historical time series exists to forecast against) rather than fabricating a number for them.
/// </summary>
public sealed record PredictiveAnalyticsSummaryDto(
    DateOnly AsOf,
    IReadOnlyList<TurnoverRiskEmployeeDto> TurnoverRisk,
    int CredentialRenewalRiskCount,
    decimal? TrainingGapPercent,
    IReadOnlyList<StaffingCoverageRowDto> UnderstaffingRisk,
    IReadOnlyList<PayrollAnomalyRowDto> PayrollAnomalies,
    IReadOnlyList<string> DeferredCapabilities);
