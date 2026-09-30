using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using GreenLand.Application.Features.Hr.WorkforcePlanning;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetExecutiveHrDashboard;

/// <summary>
/// Executive HR Dashboard (spec §116). Headcount/FTE/Vacancy/Turnover/Retention/Absenteeism/Overtime/Labor
/// Cost all reuse <see cref="WorkforcePlanningCalculator"/>'s per-org-unit rows, aggregated to one
/// organization-wide (or facility-wide) figure: counts/hours/costs are summed; percentage rates are
/// headcount-weighted averages of the per-org-unit rates (a small approximation versus recomputing from raw
/// counts, since the calculator does not expose termination/absence counts directly -- documented rather
/// than hidden). Payroll Cost is Gross Payroll (sum of <see cref="Payslip.GrossEarnings"/> for the period),
/// deliberately distinct from Labor Cost (Gross Earnings + Employer Contributions -- the fuller
/// cost-to-company figure). Training Compliance % and Credential Compliance % reuse
/// <see cref="DashboardMetrics"/>. Average Performance Rating reads every
/// <see cref="PerformanceReview.OverallScore"/> (or its latest calibrated score, if adjusted) for reviews
/// whose period falls inside the requested window -- a period-driven figure, not cycle-driven, so this
/// dashboard needs no separate CycleId parameter.
/// </summary>
public sealed class GetExecutiveHrDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetExecutiveHrDashboardQuery, Result<ExecutiveHrDashboardDto>>
{
    private const int DefaultRetirementAge = 60;
    private const int DefaultRetirementRiskWindowYears = 5;

    private static readonly RequisitionStatus[] OpenRequisitionStatuses =
        [RequisitionStatus.PendingApproval, RequisitionStatus.Approved, RequisitionStatus.Published, RequisitionStatus.OnHold];

    public async Task<Result<ExecutiveHrDashboardDto>> Handle(GetExecutiveHrDashboardQuery request, CancellationToken cancellationToken)
    {
        var summary = await WorkforcePlanningCalculator.ComputeAsync(
            dbContext, dateTimeProvider, request.PeriodStart, request.PeriodEnd, request.FacilityId, null,
            DefaultRetirementAge, DefaultRetirementRiskWindowYears, cancellationToken);

        var headcount = summary.Rows.Sum(r => r.CurrentHeadcount);
        var fte = summary.Rows.Sum(r => r.CurrentFte);
        var requiredHeadcount = summary.Rows.Sum(r => r.RequiredHeadcount);

        var vacancyRatePercent = requiredHeadcount == 0 ? (decimal?)null : Math.Round((requiredHeadcount - headcount) * 100m / requiredHeadcount, 2);
        var turnoverRatePercent = WeightedAverage(summary.Rows.Select(r => (r.TurnoverRatePercent, (decimal)r.CurrentHeadcount)));
        var absenteeismRatePercent = WeightedAverage(summary.Rows.Select(r => (r.AbsenceRatePercent, (decimal)r.CurrentHeadcount)));

        var payrollCost = await ComputePayrollCostAsync(request, cancellationToken);
        var openRequisitionCount = await ComputeOpenRequisitionCountAsync(request, cancellationToken);
        var averagePerformanceRating = await ComputeAveragePerformanceRatingAsync(request, cancellationToken);

        var training = await DashboardMetrics.ComputeTrainingComplianceAsync(dbContext, dateTimeProvider, null, request.FacilityId, cancellationToken);
        var credentials = await DashboardMetrics.ComputeCredentialComplianceAsync(dbContext, dateTimeProvider, request.FacilityId, cancellationToken);

        return Result.Success(new ExecutiveHrDashboardDto(
            request.PeriodStart, request.PeriodEnd, headcount, fte, vacancyRatePercent, turnoverRatePercent,
            turnoverRatePercent is null ? null : 100m - turnoverRatePercent, absenteeismRatePercent,
            Math.Round(summary.Rows.Sum(r => r.OvertimeHours), 2), Math.Round(summary.Rows.Sum(r => r.OvertimeCost), 2),
            Math.Round(summary.Rows.Sum(r => r.LaborCost), 2), payrollCost, openRequisitionCount,
            training.CompliancePercent, averagePerformanceRating, credentials.CompliancePercent));
    }

    private static decimal? WeightedAverage(IEnumerable<(decimal? Rate, decimal Weight)> values)
    {
        var withRate = values.Where(v => v.Rate is not null && v.Weight > 0).ToList();

        if (withRate.Count == 0)
            return null;

        var totalWeight = withRate.Sum(v => v.Weight);
        return Math.Round(withRate.Sum(v => v.Rate!.Value * v.Weight) / totalWeight, 2);
    }

    private async Task<decimal> ComputePayrollCostAsync(GetExecutiveHrDashboardQuery request, CancellationToken cancellationToken)
    {
        var query =
            from ps in dbContext.Payslips.AsNoTracking()
            where ps.Status != PayslipStatus.Voided && ps.Status != PayslipStatus.Reversed
            join run in dbContext.PayrollRuns.AsNoTracking() on ps.PayrollRunId equals run.Id
            where run.PayPeriodStart <= request.PeriodEnd && run.PayPeriodEnd >= request.PeriodStart
            select new { ps.GrossEarnings, run.FacilityId };

        if (request.FacilityId is not null)
            query = query.Where(x => x.FacilityId == request.FacilityId);

        var total = await query.SumAsync(x => (decimal?)x.GrossEarnings, cancellationToken) ?? 0m;
        return Math.Round(total, 2);
    }

    private async Task<int> ComputeOpenRequisitionCountAsync(GetExecutiveHrDashboardQuery request, CancellationToken cancellationToken)
    {
        var query =
            from r in dbContext.RecruitmentRequisitions.AsNoTracking()
            where OpenRequisitionStatuses.Contains(r.Status)
            select r;

        if (request.FacilityId is not null)
        {
            query =
                from r in query
                join p in dbContext.Positions.AsNoTracking() on r.PositionId equals p.Id
                where p.FacilityId == request.FacilityId
                select r;
        }

        return await query.CountAsync(cancellationToken);
    }

    private async Task<decimal?> ComputeAveragePerformanceRatingAsync(GetExecutiveHrDashboardQuery request, CancellationToken cancellationToken)
    {
        var query =
            from r in dbContext.PerformanceReviews.AsNoTracking()
            where (r.Status == PerformanceReviewStatus.Submitted || r.Status == PerformanceReviewStatus.Acknowledged) && r.OverallScore != null
                && r.PeriodStart <= request.PeriodEnd && r.PeriodEnd >= request.PeriodStart
            select r;

        if (request.FacilityId is not null)
        {
            query =
                from r in query
                join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
                join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
                where p.FacilityId == request.FacilityId
                select r;
        }

        var reviews = await query.ToListAsync(cancellationToken);

        if (reviews.Count == 0)
            return null;

        var reviewIds = reviews.Select(r => r.Id).ToList();

        var adjustments = await dbContext.CalibrationAdjustments.AsNoTracking()
            .Where(a => reviewIds.Contains(a.PerformanceReviewId))
            .ToListAsync(cancellationToken);

        var latestAdjustment = adjustments
            .GroupBy(a => a.PerformanceReviewId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.AdjustedAt).First().AdjustedScore);

        var effectiveScores = reviews.Select(r => latestAdjustment.GetValueOrDefault(r.Id, r.OverallScore!.Value)).ToList();

        return Math.Round(effectiveScores.Average(), 2);
    }
}
