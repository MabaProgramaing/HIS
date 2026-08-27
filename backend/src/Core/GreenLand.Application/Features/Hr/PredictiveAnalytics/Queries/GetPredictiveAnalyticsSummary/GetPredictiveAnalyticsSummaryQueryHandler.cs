using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetExpiringCredentials;
using GreenLand.Application.Features.Hr.Dashboards;
using GreenLand.Application.Features.Hr.PredictiveAnalytics.DTOs;
using GreenLand.Application.Features.Hr.WorkloadAssessments;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PredictiveAnalytics.Queries.GetPredictiveAnalyticsSummary;

/// <summary>
/// Predictive Analytics (spec §119). Every figure is a documented rule/statistic over real historical data,
/// never a trained model -- see <see cref="DTOs.PredictiveAnalyticsSummaryDto"/>'s own doc comment.
///
/// Turnover Risk: RiskScore (0-100) = TenureComponent + AbsenceComponent, where TenureComponent is 50 for
/// under 12 months' tenure (since <see cref="Employee.OriginalHireDate"/>), 25 for 12-36 months, 0 beyond,
/// and AbsenceComponent is Min(50, unexcused-absence-days-in-the-trailing-90-days x 5) -- absence counted the
/// exact same way (excluding <see cref="AbsenceType.ApprovedLeave"/>) <see cref="WorkforcePlanning.WorkforcePlanningCalculator"/>
/// already counts absenteeism. This is a heuristic screening signal, not a prediction of any individual's
/// behavior, and is never used to trigger any automated action.
///
/// Credential Renewal Risk reuses <c>GetExpiringCredentialsQueryHandler</c> directly (called as a plain
/// class, not re-dispatched through MediatR). Training Gap reuses <see cref="DashboardMetrics"/>.
/// Understaffing Risk reuses <see cref="StaffingCoverageCalculator"/>, filtered to rows with a positive gap.
///
/// Payroll Anomaly Detection: for each cost center, compares its most recent <see cref="PayrollRun"/>'s
/// total <see cref="PayslipLine"/>-free gross (<see cref="Payslip.GrossEarnings"/>) against the trailing
/// average of its prior <see cref="GetPredictiveAnalyticsSummaryQuery.PayrollAnomalyTrailingRunCount"/> runs
/// (excluding the latest); a deviation beyond the caller-supplied threshold percent is flagged. A cost
/// center with fewer than two runs of history is skipped -- there is nothing to compare against.
/// </summary>
public sealed class GetPredictiveAnalyticsSummaryQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetPredictiveAnalyticsSummaryQuery, Result<PredictiveAnalyticsSummaryDto>>
{
    private const int AbsenceLookbackDays = 90;

    private static readonly string[] DeferredCapabilities =
    [
        "Absenteeism Prediction -- no historical daily-absence time series exists to fit a forecast against; only point-in-time AbsenceRecord counts are tracked.",
        "Overtime Forecast -- OvertimeRequest history has no captured seasonal/trend baseline to forecast from.",
        "Workforce Demand Forecast -- WorkforceEstablishment reflects the current approved plan, not a projected future one; see the Workforce Report's WorkforceDemand type for the current-plan figure.",
        "Recruitment Demand -- no historical requisition-volume time series exists to forecast against."
    ];

    public async Task<Result<PredictiveAnalyticsSummaryDto>> Handle(GetPredictiveAnalyticsSummaryQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        var turnoverRisk = await ComputeTurnoverRiskAsync(request, today, cancellationToken);

        var expiringCredentialsHandler = new GetExpiringCredentialsQueryHandler(dbContext, dateTimeProvider);
        var expiringCredentials = await expiringCredentialsHandler.Handle(
            new GetExpiringCredentialsQuery(request.CredentialRenewalDaysAhead, 1, 1), cancellationToken);
        var credentialRenewalRiskCount = expiringCredentials.IsSuccess ? expiringCredentials.Value.TotalCount : 0;

        var training = await DashboardMetrics.ComputeTrainingComplianceAsync(dbContext, dateTimeProvider, request.OrgUnitId, request.FacilityId, cancellationToken);

        var understaffingRisk = (await StaffingCoverageCalculator.ComputeAsync(dbContext, request.FacilityId, request.OrgUnitId, cancellationToken))
            .Where(r => r.Gap > 0)
            .OrderByDescending(r => r.Gap)
            .ToList();

        var payrollAnomalies = await ComputePayrollAnomaliesAsync(request, cancellationToken);

        return Result.Success(new PredictiveAnalyticsSummaryDto(
            today, turnoverRisk, credentialRenewalRiskCount, training.GapPercent, understaffingRisk, payrollAnomalies, DeferredCapabilities));
    }

    private async Task<List<TurnoverRiskEmployeeDto>> ComputeTurnoverRiskAsync(
        GetPredictiveAnalyticsSummaryQuery request, DateOnly today, CancellationToken cancellationToken)
    {
        var query =
            from e in dbContext.Employees.AsNoTracking()
            where e.IsActive && e.EmploymentStatus == EmploymentStatus.Active
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            select new { e.Id, Name = e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber, e.OriginalHireDate, OrgUnitName = u.Name, p.OrgUnitId, p.FacilityId };

        if (request.OrgUnitId is not null)
            query = query.Where(x => x.OrgUnitId == request.OrgUnitId);

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == request.FacilityId);

        var employees = await query.ToListAsync(cancellationToken);
        var employeeIds = employees.Select(x => x.Id).ToList();

        var lookbackStart = today.AddDays(-AbsenceLookbackDays);

        var absenceCounts = await dbContext.AbsenceRecords.AsNoTracking()
            .Where(a => a.AbsenceType != AbsenceType.ApprovedLeave && a.AbsenceDate >= lookbackStart && a.AbsenceDate <= today && employeeIds.Contains(a.EmployeeId))
            .GroupBy(a => a.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.EmployeeId, x => x.Count, cancellationToken);

        var rows = employees.Select(e =>
        {
            var tenureMonths = MonthsBetween(e.OriginalHireDate, today);
            var recentAbsenceDays = absenceCounts.GetValueOrDefault(e.Id, 0);

            var tenureComponent = tenureMonths < 12 ? 50 : tenureMonths < 36 ? 25 : 0;
            var absenceComponent = Math.Min(50, recentAbsenceDays * 5);

            return new TurnoverRiskEmployeeDto(e.Id, e.Name, e.EmployeeNumber, e.OrgUnitName, tenureMonths, recentAbsenceDays, tenureComponent + absenceComponent);
        });

        return rows.OrderByDescending(r => r.RiskScore).Take(request.TurnoverRiskTopN).ToList();
    }

    private static int MonthsBetween(DateOnly from, DateOnly to)
    {
        var months = (to.Year - from.Year) * 12 + (to.Month - from.Month);

        if (to.Day < from.Day)
            months--;

        return Math.Max(0, months);
    }

    private async Task<List<PayrollAnomalyRowDto>> ComputePayrollAnomaliesAsync(GetPredictiveAnalyticsSummaryQuery request, CancellationToken cancellationToken)
    {
        var runsQuery = dbContext.PayrollRuns.AsNoTracking().AsQueryable();

        if (request.FacilityId is not null)
            runsQuery = runsQuery.Where(r => r.FacilityId == request.FacilityId);

        var runs = await runsQuery
            .OrderByDescending(r => r.PayPeriodStart)
            .Take(request.PayrollAnomalyTrailingRunCount + 1)
            .Select(r => new { r.Id, r.PayrollRunNumber, r.PayPeriodStart })
            .ToListAsync(cancellationToken);

        if (runs.Count < 2)
            return [];

        var runIds = runs.Select(r => r.Id).ToList();

        var totalsByRunAndCostCenter = await (
            from ps in dbContext.Payslips.AsNoTracking()
            where runIds.Contains(ps.PayrollRunId) && ps.Status != PayslipStatus.Voided && ps.Status != PayslipStatus.Reversed
            join p in dbContext.Positions.AsNoTracking() on ps.PositionId equals p.Id
            group ps.GrossEarnings by new { ps.PayrollRunId, p.CostCenterId } into g
            select new { g.Key.PayrollRunId, g.Key.CostCenterId, Total = g.Sum() })
            .ToListAsync(cancellationToken);

        var costCenterIds = totalsByRunAndCostCenter.Where(x => x.CostCenterId != null).Select(x => x.CostCenterId!.Value).Distinct().ToList();
        var costCenterNames = await dbContext.CostCenters.AsNoTracking().Where(c => costCenterIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var runOrder = runs.OrderBy(r => r.PayPeriodStart).ToList();
        var runInfoById = runs.ToDictionary(r => r.Id, r => r.PayrollRunNumber);

        var anomalies = new List<PayrollAnomalyRowDto>();

        foreach (var group in totalsByRunAndCostCenter.GroupBy(x => x.CostCenterId))
        {
            // Same run ordering as runOrder, oldest first, so "latest" is always the last element.
            var series = runOrder
                .Select(r => group.FirstOrDefault(x => x.PayrollRunId == r.Id))
                .Where(x => x is not null)
                .Select(x => x!.Total)
                .ToList();

            if (series.Count < 2)
                continue;

            var latest = series[^1];
            var trailing = series.Take(series.Count - 1).ToList();
            var trailingAverage = trailing.Average();

            if (trailingAverage == 0)
                continue;

            var deviationPercent = Math.Round((latest - trailingAverage) * 100m / trailingAverage, 1);

            if (Math.Abs(deviationPercent) <= request.PayrollAnomalyThresholdPercent)
                continue;

            var latestRunId = runOrder.Last(r => group.Any(x => x.PayrollRunId == r.Id)).Id;

            anomalies.Add(new PayrollAnomalyRowDto(
                group.Key, group.Key is null ? "(No Cost Center)" : costCenterNames.GetValueOrDefault(group.Key.Value, "(unknown)"),
                runInfoById.GetValueOrDefault(latestRunId, "(unknown run)"), Math.Round(latest, 2), Math.Round(trailingAverage, 2), deviationPercent));
        }

        return anomalies.OrderByDescending(a => Math.Abs(a.DeviationPercent)).ToList();
    }
}
