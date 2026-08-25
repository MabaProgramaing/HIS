namespace GreenLand.Application.Features.Hr.Dashboards.DTOs;

public sealed record PayrollDashboardTrendPointDto(string PayrollRunNumber, DateOnly PayPeriodStart, DateOnly PayPeriodEnd, decimal GrossEarnings, decimal NetPay);

public sealed record PayrollDashboardDepartmentCostRowDto(Guid OrgUnitId, string OrgUnitName, decimal TotalCost);

public sealed record PayrollDashboardCostCenterCostRowDto(Guid? CostCenterId, string CostCenterName, decimal TotalCost);

/// <summary>The Payroll Dashboard (spec §118), scoped to one <see cref="Domain.Entities.Hr.PayrollRun"/>. See
/// <see cref="Queries.GetPayrollDashboard.GetPayrollDashboardQueryHandler"/> for exactly how each figure is
/// derived and which existing calculator it reuses.</summary>
public sealed record PayrollDashboardDto(
    Guid PayrollRunId,
    string PayrollRunNumber,
    DateOnly PayPeriodStart,
    DateOnly PayPeriodEnd,
    decimal GrossPayroll,
    decimal NetPayroll,
    decimal Allowances,
    decimal Overtime,
    decimal EmployerContributions,
    IReadOnlyList<PayrollDashboardDepartmentCostRowDto> DepartmentCost,
    IReadOnlyList<PayrollDashboardCostCenterCostRowDto> CostCenterCost,
    decimal? GrossVariancePercent,
    decimal? NetVariancePercent,
    IReadOnlyList<PayrollDashboardTrendPointDto> Trend);
