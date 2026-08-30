using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>One payroll run's real totals, summed from its own non-voided/non-reversed <see cref="Payslip"/>
/// rows -- the same "sum the payslips, exclude Voided/Reversed" convention <c>WorkforcePlanningCalculator</c>/
/// <c>WorkforceCostingCalculator</c> already use.</summary>
public sealed record PayrollRunTotalsDto(
    Guid PayrollRunId,
    string PayrollRunNumber,
    DateOnly PayPeriodStart,
    DateOnly PayPeriodEnd,
    int PayslipCount,
    decimal GrossEarnings,
    decimal TotalDeductions,
    decimal TotalEmployerContributions,
    decimal NetPay,
    string? Currency);

/// <summary>
/// Shared per-run payroll totals, extracted so the Payroll Reports (spec §113, Summary/Variance sub-types)
/// and the Payroll Dashboard (spec §118, Gross/Net Payroll, Payroll Variance, Payroll Trend) genuinely reuse
/// one real computation rather than each re-summing <see cref="Payslip"/> rows independently -- the same
/// "plain static helper, not nested MediatR dispatch" precedent as <c>WorkforcePlanningCalculator</c>.
/// </summary>
public static class PayrollRunAggregator
{
    public static async Task<PayrollRunTotalsDto?> GetRunTotalsAsync(IApplicationDbContext dbContext, Guid payrollRunId, CancellationToken cancellationToken)
    {
        var run = await dbContext.PayrollRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == payrollRunId, cancellationToken);

        if (run is null)
            return null;

        var payslips = await dbContext.Payslips.AsNoTracking()
            .Where(p => p.PayrollRunId == payrollRunId && p.Status != PayslipStatus.Voided && p.Status != PayslipStatus.Reversed)
            .Select(p => new { p.GrossEarnings, p.TotalDeductions, p.TotalEmployerContributions, p.NetPay })
            .ToListAsync(cancellationToken);

        // Spec §48.1 "Totals by currency": a PayrollRun is always scoped to exactly one facility, so its
        // facility's own default currency labels the whole run's totals -- a per-payslip contract override
        // could theoretically differ, but that's a documented edge case, not the common scenario this labels.
        var currency = run.FacilityId is null
            ? null
            : await dbContext.Facilities.AsNoTracking().Where(f => f.Id == run.FacilityId).Select(f => f.Currency).FirstOrDefaultAsync(cancellationToken);

        return new PayrollRunTotalsDto(
            run.Id, run.PayrollRunNumber, run.PayPeriodStart, run.PayPeriodEnd, payslips.Count,
            Math.Round(payslips.Sum(p => p.GrossEarnings), 2), Math.Round(payslips.Sum(p => p.TotalDeductions), 2),
            Math.Round(payslips.Sum(p => p.TotalEmployerContributions), 2), Math.Round(payslips.Sum(p => p.NetPay), 2), currency);
    }

    /// <summary>The payroll run immediately preceding <paramref name="payPeriodStart"/> for the same facility
    /// (or across all facilities when <paramref name="facilityId"/> is null) -- the run-over-run comparison
    /// baseline for Payroll Variance. Not restricted by <see cref="PayrollRun.RunType"/>; the immediately
    /// prior run by pay period is used regardless of whether it was Regular/OffCycle/etc, a documented
    /// simplification since this build has no "comparable run" concept beyond chronological adjacency.</summary>
    public static async Task<PayrollRunTotalsDto?> GetPreviousRunTotalsAsync(
        IApplicationDbContext dbContext, Guid? facilityId, DateOnly payPeriodStart, CancellationToken cancellationToken)
    {
        var previous = await dbContext.PayrollRuns.AsNoTracking()
            .Where(r => r.PayPeriodStart < payPeriodStart && (facilityId == null || r.FacilityId == facilityId))
            .OrderByDescending(r => r.PayPeriodStart)
            .FirstOrDefaultAsync(cancellationToken);

        return previous is null ? null : await GetRunTotalsAsync(dbContext, previous.Id, cancellationToken);
    }

    /// <summary>Run-over-run percentage change of <paramref name="current"/> against <paramref name="previous"/>,
    /// rounded to 1 decimal place; <c>null</c> when there is no usable baseline (no previous run, or a
    /// previous value of zero would make the percentage meaningless). The one variance formula this build
    /// has -- shared by the on-demand Payroll Variance report (spec §113) and the active variance gate
    /// (spec §179) so the two never compute a different number for the same run.</summary>
    public static decimal? CalculateVariancePercent(decimal current, decimal? previous) =>
        previous is null or 0 ? null : Math.Round((current - previous.Value) * 100m / previous.Value, 1);

    public static async Task<List<PayrollRunTotalsDto>> GetRecentRunTotalsAsync(
        IApplicationDbContext dbContext, Guid? facilityId, int count, CancellationToken cancellationToken)
    {
        var runsQuery = dbContext.PayrollRuns.AsNoTracking().AsQueryable();

        if (facilityId is not null)
            runsQuery = runsQuery.Where(r => r.FacilityId == facilityId);

        var runIds = await runsQuery
            .OrderByDescending(r => r.PayPeriodStart)
            .Take(count)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        var result = new List<PayrollRunTotalsDto>();

        foreach (var runId in runIds)
        {
            var totals = await GetRunTotalsAsync(dbContext, runId, cancellationToken);

            if (totals is not null)
                result.Add(totals);
        }

        return result.OrderBy(r => r.PayPeriodStart).ToList();
    }
}
