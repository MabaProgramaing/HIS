using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding;

/// <summary>
/// The Final Settlement computation (spec §99) -- a plain static helper, the same "callable engine, not a
/// stored snapshot" shape as <c>WorkforceCostingCalculator</c>/<c>WorkforcePlanningCalculator</c>.
/// Deliberately does NOT reuse <c>PayrollCalculationRunner.CalculateForEmployeeAsync</c> wholesale: that
/// runner's "BASIC" line is a *full period's* base salary and its loan line is *one installment* -- both
/// correct for an ordinary pay period, both wrong for closing out a stint (which needs salary prorated only
/// to <see cref="OffboardingCase.LastWorkingDate"/>, and the loan's *entire remaining balance*, not one more
/// installment). What genuinely is reused is the runner's exact daily-rate formula
/// (<c>baseSalary / calendarDaysInPeriod</c>, already established for <see cref="PayrollCalculationMethod.UnpaidLeaveDaysRate"/>
/// and Phase 12's leave-liability report) and its "synthetic null-<see cref="PayslipLine.PayrollComponentId"/>
/// line, no catalog dependency" shape for lines with no real <see cref="PayrollComponent"/> catalog row
/// behind them (this build has no seeded "Leave Encashment"/"End-of-Service Benefit" component, so requiring
/// one would make offboarding depend on manual catalog setup that may not exist in a fresh environment).
///
/// Bonuses and Allowances are honestly surfaced as 0 -- this codebase tracks neither a "pending bonus" nor
/// a "pending allowance" balance anywhere outside an already-processed ordinary payroll run (no accrual
/// entity for either exists), so fabricating a number here would misrepresent real data, matching
/// <c>WorkforceCostingCalculator</c>'s precedent for Recruitment Cost. Deductions is the same honest 0 for
/// the same reason. HR can add any of the three as a real amount to the created run via the existing
/// <c>AddManualPayslipLineCommand</c> before the run leaves <see cref="PayslipStatus.Calculated"/>, exactly
/// like any other payroll run -- this phase does not need to duplicate that mechanism.
///
/// Overtime is real, not zero, when a real rate exists: any <see cref="OvertimeStatus.Validated"/>
/// <see cref="OvertimeRequest"/> dated after the employee's last actually-paid payroll period (so it is
/// genuinely not yet paid) through <see cref="OffboardingCase.LastWorkingDate"/>, priced using the same
/// active <see cref="PayrollComponent"/> catalog match (facility/employee type/job grade)
/// <c>PayrollCalculationRunner</c> uses for <see cref="PayrollCalculationMethod.OvertimeHoursRate"/>. If no
/// such catalog component is configured, this is honestly 0 (no rate exists to price it with) rather than a
/// fabricated number.
///
/// Asset Liabilities is always null: <see cref="EmployeeAsset"/> carries no cost/value field anywhere in
/// this codebase (spec §95's asset tracking never added one), so there is no real number to sum even though
/// spec §99 asks for one "if legally permissible" -- an honest gap, not a fabricated placeholder.
///
/// End-of-Service Benefit uses <see cref="EndOfServicePolicy.DaysPerYear"/> days' pay per completed year of
/// service (spec §130 "End-of-Service"), resolved from an active <see cref="EndOfServicePolicy"/> for the
/// employee's facility, falling back to an active company-wide policy (<c>FacilityId == null</c>), falling
/// back to <see cref="EndOfServiceDaysPerYear"/> (21m, this build's original hardcoded default) only when no
/// policy exists anywhere -- preserving today's exact behavior for a fresh/unconfigured environment. Tenure
/// is measured from <see cref="Employee.OriginalHireDate"/> to <see cref="OffboardingCase.LastWorkingDate"/>
/// minus any <see cref="ServiceBreak"/> days flagged <see cref="ServiceBreak.CountsAgainstEndOfService"/> --
/// this build's one real, in-scope consumer of that flag (see the entity's own doc-comment on why every
/// other calculator is deliberately left alone). Deliberately minimal -- one rate, no tiered brackets by
/// years of service -- matching this build's "fixed fields, never a DSL" precedent already used for
/// <see cref="EmployeeLoan"/>'s flat-interest formula.
/// </summary>
public static class FinalSettlementCalculator
{
    public const decimal EndOfServiceDaysPerYear = 21m;

    public const string AssetLiabilitiesNote =
        "Not tracked: EmployeeAsset (spec §95) has no cost/value field anywhere in this codebase, so there is no real " +
        "amount to sum here even though spec §99 asks for one \"if legally permissible\" -- left null rather than fabricated.";

    public static async Task<FinalSettlementResultDto> ComputeAsync(
        IApplicationDbContext dbContext, Employee employee, DateOnly lastWorkingDate, CancellationToken cancellationToken)
    {
        // Bounded by the last working date (HIS-233). Same reason as PayrollCalculationRunner: nothing sets
        // ContractStatus.Expired, so a fixed term that ran out stays Active and end-of-service was being
        // computed from its BaseSalary. This one has a single instant rather than a period -- a settlement is
        // as of one day -- so the overlap collapses to a point comparison, but the start bound is kept for the
        // same reason it is kept there: a contract that begins after the employee left is not the one to
        // settle against. EndDate == null is open-ended and still matches.
        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == employee.Id && c.Status == ContractStatus.Active
                && c.StartDate <= lastWorkingDate
                && (c.EndDate == null || c.EndDate >= lastWorkingDate))
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        var baseSalary = activeContract?.BaseSalary ?? 0m;

        var position = await dbContext.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == employee.CurrentPositionId, cancellationToken);
        var facilityId = position?.FacilityId;
        int? jobGradeLevel = null;

        if (position?.JobGradeId is not null)
        {
            var grade = await dbContext.JobGrades.AsNoTracking().FirstOrDefaultAsync(g => g.Id == position.JobGradeId, cancellationToken);
            jobGradeLevel = grade?.Level;
        }

        // The last ordinary (non-FinalSettlement) run whose payslip for this employee actually reached
        // Locked/Reversed -- i.e. genuinely paid -- defines both "paid through" and the period length the
        // daily rate reuses, matching what this employee's own payroll cadence already established rather
        // than an arbitrary calendar convention.
        var lastPaidRun = await (
            from ps in dbContext.Payslips.AsNoTracking()
            where ps.EmployeeId == employee.Id && (ps.Status == PayslipStatus.Locked || ps.Status == PayslipStatus.Reversed)
            join run in dbContext.PayrollRuns.AsNoTracking() on ps.PayrollRunId equals run.Id
            where run.RunType != PayrollRunType.FinalSettlement
            orderby run.PayPeriodEnd descending
            select new { run.PayPeriodStart, run.PayPeriodEnd })
            .FirstOrDefaultAsync(cancellationToken);

        DateOnly paidThroughDate;
        int calendarDaysInPeriod;

        if (lastPaidRun is not null)
        {
            paidThroughDate = lastPaidRun.PayPeriodEnd;
            calendarDaysInPeriod = lastPaidRun.PayPeriodEnd.DayNumber - lastPaidRun.PayPeriodStart.DayNumber + 1;
        }
        else
        {
            var monthStart = new DateOnly(lastWorkingDate.Year, lastWorkingDate.Month, 1);
            paidThroughDate = monthStart.AddDays(-1);
            calendarDaysInPeriod = DateTime.DaysInMonth(lastWorkingDate.Year, lastWorkingDate.Month);
        }

        if (calendarDaysInPeriod <= 0)
            calendarDaysInPeriod = 30;

        var dailyRate = Math.Round(baseSalary / calendarDaysInPeriod, 2, MidpointRounding.AwayFromZero);

        var outstandingDays = Math.Max(0, lastWorkingDate.DayNumber - paidThroughDate.DayNumber);
        var outstandingSalary = Math.Round(dailyRate * outstandingDays, 2, MidpointRounding.AwayFromZero);

        // Leave Encashment: every paid leave type's remaining balance for the policy year the employee
        // separates in, at the same daily rate -- spec §99, reusing the exact "RemainingBalance x daily
        // rate" this build already established.
        var leaveBalances = await (
            from b in dbContext.LeaveBalances.AsNoTracking()
            where b.EmployeeId == employee.Id && b.PolicyYear == lastWorkingDate.Year && b.RemainingBalance > 0
            join lt in dbContext.LeaveTypes.AsNoTracking() on b.LeaveTypeId equals lt.Id
            where lt.IsPaid
            select new { lt.Id, lt.Name, b.RemainingBalance })
            .ToListAsync(cancellationToken);

        var leaveEncashmentLines = leaveBalances
            .Select(b => new LeaveEncashmentLineDto(b.Id, b.Name, b.RemainingBalance, Math.Round(dailyRate * b.RemainingBalance, 2, MidpointRounding.AwayFromZero)))
            .ToList();

        var leaveEncashment = leaveEncashmentLines.Sum(l => l.Amount);

        // Overtime: Validated overtime the employee genuinely was never paid for (dated after the last
        // actually-paid period), priced with the same active OvertimeHoursRate PayrollComponent
        // PayrollCalculationRunner matches on -- honestly 0 if no such catalog component is configured.
        var pendingOvertimeMinutes = await dbContext.OvertimeRequests.AsNoTracking()
            .Where(o => o.EmployeeId == employee.Id && o.Status == OvertimeStatus.Validated
                && o.OvertimeDate > paidThroughDate && o.OvertimeDate <= lastWorkingDate)
            .SumAsync(o => (int?)o.ValidatedActualMinutes, cancellationToken) ?? 0;

        decimal overtime = 0m;

        if (pendingOvertimeMinutes > 0)
        {
            var overtimeComponent = await dbContext.PayrollComponents.AsNoTracking()
                .Where(c => c.IsActive && c.CalculationMethod == PayrollCalculationMethod.OvertimeHoursRate)
                .Where(c => c.FacilityId == null || c.FacilityId == facilityId)
                .Where(c => c.EmployeeType == null || c.EmployeeType == employee.EmployeeType)
                .Where(c => c.MinJobGradeLevel == null || (jobGradeLevel != null && jobGradeLevel >= c.MinJobGradeLevel))
                .OrderBy(c => c.CalculationOrder)
                .FirstOrDefaultAsync(cancellationToken);

            if (overtimeComponent?.RateValue is { } rate)
                overtime = Math.Round(rate * pendingOvertimeMinutes / 60m, 2, MidpointRounding.AwayFromZero);
        }

        // Loans/Advances: the employee's entire remaining Active balance, regardless of LoanType
        // (EmployeeLoan/SalaryAdvance/EmergencyAdvance all settle the same way at separation).
        var loans = await dbContext.EmployeeLoans.AsNoTracking()
            .Where(l => l.EmployeeId == employee.Id && l.Status == LoanStatus.Active)
            .SumAsync(l => (decimal?)l.Balance, cancellationToken) ?? 0m;

        // End-of-Service Benefit: completed years of tenure from OriginalHireDate, less any ServiceBreak
        // days flagged CountsAgainstEndOfService that fall within the tenure window.
        var breaks = await dbContext.ServiceBreaks.AsNoTracking()
            .Where(b => b.EmployeeId == employee.Id && b.CountsAgainstEndOfService && b.BreakStart <= lastWorkingDate)
            .Select(b => new { b.BreakStart, b.BreakEnd })
            .ToListAsync(cancellationToken);

        var tenureDays = lastWorkingDate.DayNumber - employee.OriginalHireDate.DayNumber;

        foreach (var brk in breaks)
        {
            var clippedStart = brk.BreakStart < employee.OriginalHireDate ? employee.OriginalHireDate : brk.BreakStart;
            var effectiveEnd = brk.BreakEnd ?? lastWorkingDate;
            var clippedEnd = effectiveEnd > lastWorkingDate ? lastWorkingDate : effectiveEnd;

            if (clippedEnd >= clippedStart)
                tenureDays -= clippedEnd.DayNumber - clippedStart.DayNumber + 1;
        }

        tenureDays = Math.Max(0, tenureDays);
        var completedYears = tenureDays / 365;

        // Spec §130 "End-of-Service": an active facility-specific policy wins, then an active company-wide
        // one, then this build's original hardcoded 21m -- preserving today's exact result for anyone with
        // no policy configured at all. Resolves the version effective on lastWorkingDate itself (P1
        // gap-analysis finding: policy versioning), not whichever version is active when this calculation
        // happens to run, so a settlement computed after a rate revision still uses the rate that actually
        // applied on this employee's last working date.
        var facilityPolicy = facilityId is not null
            ? await dbContext.EndOfServicePolicies.AsNoTracking()
                .Where(p => p.FacilityId == facilityId && p.IsActive && p.EffectiveFrom <= lastWorkingDate)
                .OrderByDescending(p => p.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var companyWidePolicy = facilityPolicy is null
            ? await dbContext.EndOfServicePolicies.AsNoTracking()
                .Where(p => p.FacilityId == null && p.IsActive && p.EffectiveFrom <= lastWorkingDate)
                .OrderByDescending(p => p.EffectiveFrom)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var endOfServiceDaysPerYear = facilityPolicy?.DaysPerYear ?? companyWidePolicy?.DaysPerYear ?? EndOfServiceDaysPerYear;

        var endOfServiceNote =
            $"{endOfServiceDaysPerYear:0.##} days' basic daily pay per completed year of service (from OriginalHireDate, less any " +
            "ServiceBreak days flagged CountsAgainstEndOfService) -- " + (facilityPolicy is not null
                ? "from this employee's facility-specific EndOfServicePolicy."
                : companyWidePolicy is not null
                    ? "from the active company-wide EndOfServicePolicy."
                    : "this build's original default (no EndOfServicePolicy configured), a common regional end-of-service gratuity convention.");

        var endOfServiceBenefit = Math.Round(completedYears * endOfServiceDaysPerYear * dailyRate, 2, MidpointRounding.AwayFromZero);

        const decimal bonuses = 0m;
        const decimal allowances = 0m;
        const decimal deductions = 0m;

        var finalNetPayment = outstandingSalary + leaveEncashment + overtime + bonuses + allowances + endOfServiceBenefit - loans - deductions;

        return new FinalSettlementResultDto(
            employee.Id,
            lastWorkingDate,
            baseSalary,
            dailyRate,
            calendarDaysInPeriod,
            paidThroughDate,
            outstandingSalary,
            leaveEncashment,
            leaveEncashmentLines,
            overtime,
            bonuses,
            allowances,
            completedYears,
            endOfServiceBenefit,
            endOfServiceNote,
            loans,
            deductions,
            null,
            AssetLiabilitiesNote,
            Math.Round(finalNetPayment, 2, MidpointRounding.AwayFromZero));
    }
}
