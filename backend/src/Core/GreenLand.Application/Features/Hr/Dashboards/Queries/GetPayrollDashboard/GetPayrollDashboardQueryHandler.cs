using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using GreenLand.Application.Features.Hr.Reports;
using GreenLand.Application.Features.Hr.WorkforceCosting;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetPayrollDashboard;

/// <summary>
/// Payroll Dashboard (spec §118), anchored to one <see cref="Domain.Entities.Hr.PayrollRun"/>. Gross/Net
/// Payroll and the run-over-run Variance reuse <see cref="PayrollRunAggregator"/>; Allowances/Overtime/
/// Employer Contributions and the Department/Cost Center Cost breakdowns reuse
/// <see cref="WorkforceCostingCalculator"/>'s per-org-unit rows (scoped to the run's own facility and pay
/// period, matching <c>GetPayrollReportQueryHandler</c>'s own reuse of both calculators). Trend reuses
/// <see cref="PayrollRunAggregator.GetRecentRunTotalsAsync"/> for the same facility.
/// </summary>
public sealed class GetPayrollDashboardQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPayrollDashboardQuery, Result<PayrollDashboardDto>>
{
    public async Task<Result<PayrollDashboardDto>> Handle(GetPayrollDashboardQuery request, CancellationToken cancellationToken)
    {
        var run = await dbContext.PayrollRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure<PayrollDashboardDto>(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        var totals = await PayrollRunAggregator.GetRunTotalsAsync(dbContext, run.Id, cancellationToken);
        var previous = await PayrollRunAggregator.GetPreviousRunTotalsAsync(dbContext, run.FacilityId, run.PayPeriodStart, cancellationToken);
        var trend = await PayrollRunAggregator.GetRecentRunTotalsAsync(dbContext, run.FacilityId, request.TrendRunCount, cancellationToken);

        var costing = await WorkforceCostingCalculator.ComputeAsync(
            dbContext, run.PayPeriodStart, run.PayPeriodEnd, run.FacilityId, null, null, cancellationToken);

        var departmentCost = costing.Rows
            .Select(r => new PayrollDashboardDepartmentCostRowDto(r.OrgUnitId, r.OrgUnitName, r.TotalCost))
            .OrderByDescending(r => r.TotalCost)
            .ToList();

        var costCenterCost = costing.Rows
            .GroupBy(r => (r.CostCenterId, Name: r.CostCenterName ?? "(No Cost Center)"))
            .Select(g => new PayrollDashboardCostCenterCostRowDto(g.Key.CostCenterId, g.Key.Name, g.Sum(r => r.TotalCost)))
            .OrderByDescending(r => r.TotalCost)
            .ToList();

        static decimal? Pct(decimal current, decimal? previousValue) =>
            previousValue is null or 0 ? null : Math.Round((current - previousValue.Value) * 100m / previousValue.Value, 1);

        var trendPoints = trend
            .Select(t => new PayrollDashboardTrendPointDto(t.PayrollRunNumber, t.PayPeriodStart, t.PayPeriodEnd, t.GrossEarnings, t.NetPay))
            .ToList();

        return Result.Success(new PayrollDashboardDto(
            run.Id, run.PayrollRunNumber, run.PayPeriodStart, run.PayPeriodEnd,
            totals?.GrossEarnings ?? 0m, totals?.NetPay ?? 0m,
            Math.Round(costing.Rows.Sum(r => r.AllowanceCost), 2), Math.Round(costing.Rows.Sum(r => r.OvertimeCost), 2),
            Math.Round(costing.Rows.Sum(r => r.EmployerContributionCost), 2), departmentCost, costCenterCost,
            Pct(totals?.GrossEarnings ?? 0m, previous?.GrossEarnings), Pct(totals?.NetPay ?? 0m, previous?.NetPay), trendPoints));
    }
}
