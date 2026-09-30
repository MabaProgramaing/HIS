using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Features.Hr.LeavePolicies;
using GreenLand.Application.Features.Hr.LoansAndAdvances;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns;

/// <summary>
/// The Application-layer half of the Payroll Formula Engine (spec §53) -- a plain static helper, matching
/// this build's "callable engine, not a background job" precedent (<c>AttendanceRecalculationRunner</c>/
/// <c>RosterConflictDetector</c>/<c>AbsenceReconciliationRunner</c>). Reads every real input a prior phase
/// already computed -- <see cref="AttendanceRecord"/>'s classified minutes (Phase 5), <see cref="OvertimeRequest"/>'s
/// validated minutes and <see cref="CallBackEvent"/>/<see cref="OnCallActivation"/>'s real amounts (Phase 6),
/// unpaid <see cref="LeaveRequest"/> days (Phase 7) -- and builds one <see cref="Payslip"/> +
/// <see cref="PayslipLine"/> set per employee. Deliberately reads every input into memory in one batch of
/// queries per employee before writing anything, so it never needs to read its own unsaved write back
/// through the DbContext (the exact gotcha already fixed twice, in Phase 5 punch ingestion and Phase 7 leave
/// approval).
///
/// Only pays <see cref="OvertimeRequest"/> rows already <see cref="OvertimeStatus.Validated"/> -- an
/// unvalidated overtime request is a payroll *exception*, not silently-paid overtime, since Phase 6 built
/// the Validate step specifically so payroll would have an authorized number.
///
/// Spec §18.2 premium mutual exclusion, extended to Overtime: a weekend/holiday day's Weekend/Holiday
/// minutes cover every minute actually worked that day (<c>AttendanceCalculator</c> derives them from the
/// same raw workingMinutes overtime is measured against), so paying full overtime AND the full weekend/
/// holiday premium for the same overlapping minutes would double-pay them. Each <see cref="OvertimeRequest.OvertimeDate"/>'s
/// validated minutes are subtracted from that specific day's Weekend/Holiday minutes before the period
/// total feeds <c>WeekendMinutesRate</c>/<c>HolidayMinutesRate</c> -- overtime itself is still paid in full
/// via <c>OvertimeHoursRate</c>, so no minute goes unpaid, it just isn't paid under two premiums at once.
/// <see cref="PayrollSourceEventType.LeaveEncashment"/>
/// is deliberately never auto-computed here (see <c>AddManualPayslipLineCommand</c>) -- unlike a call-back or
/// on-call event, "how many days to encash this run" has no natural period-based trigger; it is always a
/// discrete, HR-specified amount.
///
/// Loans and Advances (spec §63, Phase 9) integrate here too: every <see cref="EmployeeLoan"/> that is
/// <see cref="LoanStatus.Active"/> with a positive <see cref="EmployeeLoan.Balance"/> gets a synthetic
/// "Loan Repayment" deduction line -- <see cref="PayslipLine.PayrollComponentId"/> stays null, the same
/// nullable-catalog-reference pattern already used for the Basic Salary line, since no catalog row backs a
/// loan installment either. <see cref="EmployeeLoan.ApplyInstallment"/> only ever runs the first time a
/// given <see cref="PayrollRun"/> calculates a given loan (tracked via the fixed "LOAN" code plus the loan
/// id trailing <see cref="PayslipLine.ComponentNameSnapshot"/>, surviving into the soft-deleted line
/// history a recalculation reads back -- <see cref="PayslipLine.ComponentCodeSnapshot"/> is too short to
/// hold a full id) -- a recalculation of the same still-open run reuses the amount already charged rather
/// than decrementing the balance again.
/// Reversing a run does not credit a loan's balance back (<c>ReversePayrollRunCommandHandler</c> generically
/// negates every existing line's amount without re-deriving domain-specific side effects); an honest scoping
/// gap, not a fabricated integration, documented here rather than silently left ambiguous.
///
/// Late-arrival minutes (spec §18) no longer dock pay via <see cref="PayrollCalculationMethod.LateMinutesRate"/>
/// (a deliberate, permanent no-op now) -- per an explicit user policy decision, they instead draw down the
/// balance of whichever active <see cref="LeaveType"/> an admin has flagged
/// (<see cref="LeaveType.IsUsedForLateArrivalDeduction"/>), converting minutes to a day-fraction against each
/// day's own <see cref="AttendanceRecord.RequiredMinutes"/> (8 hours late on an 8-hour day is a full day, 5
/// hours late is 5/8). Posted as a <see cref="LeaveLedgerEntryType.Adjustment"/> (the only entry type that
/// moves <see cref="LeaveBalance.RemainingBalance"/> directly without a prior <see cref="LeaveLedgerEntryType.Reservation"/>,
/// matching how an HR correction already works) via <see cref="LeaveLedgerPoster"/>, capped by the matched
/// <see cref="LeavePolicy"/>'s own negative-balance rule (never rejected outright -- a system-computed
/// deduction capping itself and flagging the shortfall as a payroll exception is safer than either failing
/// the whole run or silently going more negative than policy allows). No leave type configured, no governing
/// policy, or a negative-balance cap are all reported as a payroll exception (the same soft-exception
/// treatment already given to unvalidated overtime), never a hard failure.
/// </summary>
public static class PayrollCalculationRunner
{
    private const string LoanRepaymentCode = "LOAN";
    private const string LateArrivalReferenceType = "PayrollRun-LateArrival";

    public sealed record EmployeeCalculationResult(bool Success, string? ExceptionMessage);

    public static async Task<EmployeeCalculationResult> CalculateForEmployeeAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, PayrollRun run, Guid employeeId, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(employeeId, cancellationToken);

        if (employee is null)
            return new EmployeeCalculationResult(false, $"Employee '{employeeId}' was not found.");

        // A PERIOD OVERLAP, not a status test alone (HIS-233). Selecting on Status == Active with no date
        // bound pays a fixed term that simply ran out: nothing sets ContractStatus.Expired -- the entity's
        // MarkExpired() has no caller anywhere -- so a lapsed contract stays Active for ever and this query
        // kept finding it. The shape is the one WorkforceCostingCalculator.cs:126 and
        // WorkforcePlanningCalculator.cs:66 already use for the same question, rather than one invented here:
        // status AND dates, with the start bound too, so a contract that has not begun yet is also excluded.
        // EndDate == null is open-ended and must keep matching indefinitely.
        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId && c.Status == ContractStatus.Active
                && c.StartDate <= run.PayPeriodEnd
                && (c.EndDate == null || c.EndDate >= run.PayPeriodStart))
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeContract?.BaseSalary is null)
            return new EmployeeCalculationResult(false, $"{employee.Name.FirstName} {employee.Name.LastName} has no active contract with a base salary.");

        var baseSalary = activeContract.BaseSalary.Value;

        var position = await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var facilityId = position?.FacilityId;

        // Spec §17/§48.1 "Currency and pay frequency": the contract's own override wins; a contract with none set
        // falls back to its facility's default rather than being left ambiguous.
        var facilityCurrency = facilityId is null
            ? null
            : await dbContext.Facilities.AsNoTracking().Where(f => f.Id == facilityId).Select(f => f.Currency).FirstOrDefaultAsync(cancellationToken);
        var currency = activeContract.Currency ?? facilityCurrency;

        int? jobGradeLevel = null;

        if (position?.JobGradeId is not null)
        {
            var jobGrade = await unitOfWork.Repository<JobGrade>().GetByIdAsync(position.JobGradeId.Value, cancellationToken);
            jobGradeLevel = jobGrade?.Level;
        }

        var components = await dbContext.PayrollComponents.AsNoTracking()
            .Where(c => c.IsActive)
            .Where(c => c.FacilityId == null || c.FacilityId == facilityId)
            .Where(c => c.EmployeeType == null || c.EmployeeType == employee.EmployeeType)
            .Where(c => c.MinJobGradeLevel == null || (jobGradeLevel != null && jobGradeLevel >= c.MinJobGradeLevel))
            .OrderBy(c => c.CalculationOrder)
            .ToListAsync(cancellationToken);

        var periodStart = run.PayPeriodStart;
        var periodEnd = run.PayPeriodEnd;

        var validatedOvertimeByDate = await dbContext.OvertimeRequests.AsNoTracking()
            .Where(o => o.EmployeeId == employeeId && o.Status == OvertimeStatus.Validated && o.OvertimeDate >= periodStart && o.OvertimeDate <= periodEnd)
            .GroupBy(o => o.OvertimeDate)
            .Select(g => new { Date = g.Key, Minutes = g.Sum(o => o.ValidatedActualMinutes ?? 0) })
            .ToDictionaryAsync(x => x.Date, x => x.Minutes, cancellationToken);

        var validatedOvertimeMinutes = validatedOvertimeByDate.Values.Sum();

        var unvalidatedOvertimeCount = await dbContext.OvertimeRequests.AsNoTracking()
            .CountAsync(o => o.EmployeeId == employeeId && o.Status == OvertimeStatus.Approved && o.OvertimeDate >= periodStart && o.OvertimeDate <= periodEnd, cancellationToken);

        var attendanceRecords = await dbContext.AttendanceRecords.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.AttendanceDate >= periodStart && a.AttendanceDate <= periodEnd)
            .ToListAsync(cancellationToken);

        var nightMinutes = attendanceRecords.Sum(a => a.NightMinutes);

        // Spec §18.2 premium mutual exclusion, extended: a day's Weekend/Holiday minutes already count every
        // minute actually worked that day, overtime included (AttendanceCalculator.Calculate derives both from
        // the same raw workingMinutes) -- so validated overtime paid for a weekend/holiday day would otherwise
        // ALSO draw the weekend/holiday premium for the exact same minutes. Each day's own validated overtime
        // (matched by OvertimeRequest.OvertimeDate, the real per-day linkage that already exists) is subtracted
        // from that day's Weekend/Holiday minutes before the period total is paid; overtime itself is still paid
        // in full via OvertimeHoursRate below, so no minute goes unpaid, it just isn't paid twice.
        var weekendMinutes = attendanceRecords.Sum(a =>
            Math.Max(0, a.WeekendMinutes - validatedOvertimeByDate.GetValueOrDefault(a.AttendanceDate)));
        var holidayMinutes = attendanceRecords.Sum(a =>
            Math.Max(0, a.HolidayMinutes - validatedOvertimeByDate.GetValueOrDefault(a.AttendanceDate)));

        var unpaidLeaveRequests = await (
            from l in dbContext.LeaveRequests.AsNoTracking()
            join lt in dbContext.LeaveTypes.AsNoTracking() on l.LeaveTypeId equals lt.Id
            where l.EmployeeId == employeeId && l.Status == LeaveRequestStatus.Approved && !lt.IsPaid
                && l.StartDate <= periodEnd && l.StartDate >= periodStart
            select l.TotalDays)
            .ToListAsync(cancellationToken);

        var unpaidLeaveDays = unpaidLeaveRequests.Sum();
        var calendarDaysInPeriod = periodEnd.DayNumber - periodStart.DayNumber + 1;

        // Proration for an employee hired mid-period: the daily rate is always the full contractual
        // baseSalary divided across the whole period (also what UnpaidLeaveDaysRate uses below, since an
        // unpaid day's value doesn't depend on when this employee started), but the amount actually payable
        // this period is that daily rate times only the days they were actually employed. A hire on or
        // before periodStart pays the full baseSalary unchanged.
        var employmentStartInPeriod = employee.HireDate > periodStart ? employee.HireDate : periodStart;
        var daysEmployedInPeriod = Math.Max(0, periodEnd.DayNumber - employmentStartInPeriod.DayNumber + 1);

        var payableBaseSalary = daysEmployedInPeriod >= calendarDaysInPeriod
            ? baseSalary
            : Math.Round(baseSalary / calendarDaysInPeriod * daysEmployedInPeriod, 2, MidpointRounding.AwayFromZero);

        // The pay-period bound is applied client-side, after fetching only this employee's own (already
        // Approved) call-back/on-call rows, rather than as a >=/< predicate against the CallTime column
        // itself -- the SQLite provider used by the Application.Tests in-memory harness cannot translate a
        // relational (non-equality) comparison against a DateTimeOffset column at all (Npgsql, used in
        // production, has no such restriction), and a given employee's own call-back/on-call row count per
        // period is small enough that filtering the already-narrowed set in memory is not a real cost.
        var periodStartUtc = periodStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var periodEndExclusiveUtc = periodEnd.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var callBackCandidates = await dbContext.CallBackEvents.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId && c.Status == CallBackStatus.Approved)
            .Select(c => new { c.CallTime, c.Compensation })
            .ToListAsync(cancellationToken);

        var callBackCompensation = callBackCandidates
            .Where(c => c.CallTime >= periodStartUtc && c.CallTime < periodEndExclusiveUtc)
            .Sum(c => c.Compensation ?? 0m);

        var onCallCandidates = await (
            from a in dbContext.OnCallActivations.AsNoTracking()
            join s in dbContext.OnCallAssignments.AsNoTracking() on a.OnCallAssignmentId equals s.Id
            where s.EmployeeId == employeeId
            select new { a.CallTime, a.Allowance })
            .ToListAsync(cancellationToken);

        var onCallAllowance = onCallCandidates
            .Where(a => a.CallTime >= periodStartUtc && a.CallTime < periodEndExclusiveUtc)
            .Sum(a => a.Allowance ?? 0m);

        var lines = new List<(PayrollComponent? Component, string CodeSnapshot, string NameSnapshot, PayrollComponentType Type, decimal Amount)>();
        var exceptionParts = new List<string>();

        // The synthetic "Basic Salary" line every payslip gets -- sourced from the contract, not the
        // catalog, so there is no PayrollComponent row to reference. Counted first so a
        // PercentageOfGrossEarnings component (e.g. a "10% of gross" allowance) sees it, matching what
        // "gross earnings" honestly means.
        lines.Add((null, "BASIC", "Basic Salary", PayrollComponentType.Earning, payableBaseSalary));
        decimal grossEarningsSoFar = payableBaseSalary;

        foreach (var component in components)
        {
            decimal amount;

            switch (component.CalculationMethod)
            {
                case PayrollCalculationMethod.FixedAmount:
                    if (component.RequiresManualAmountPerRun || component.RateValue is null)
                        continue;
                    amount = component.RateValue.Value;
                    break;

                case PayrollCalculationMethod.PercentageOfBasicSalary:
                    amount = payableBaseSalary * (component.RateValue ?? 0) / 100m;
                    break;

                case PayrollCalculationMethod.PercentageOfGrossEarnings:
                    amount = grossEarningsSoFar * (component.RateValue ?? 0) / 100m;
                    break;

                case PayrollCalculationMethod.OvertimeHoursRate:
                    amount = (component.RateValue ?? 0) * validatedOvertimeMinutes / 60m;
                    break;

                case PayrollCalculationMethod.LateMinutesRate:
                    // Deliberately always zero: late-arrival minutes no longer dock pay -- they draw down
                    // the admin-designated leave type's balance instead (see the automatic deduction block
                    // below), per an explicit user policy decision. This enum member is kept (never removed,
                    // per this build's append-only-enum convention) so an already-configured PayrollComponent
                    // row referencing it fails softly (zero amount, no line) rather than erroring.
                    amount = 0;
                    break;

                case PayrollCalculationMethod.UnpaidLeaveDaysRate:
                    amount = calendarDaysInPeriod > 0 ? baseSalary / calendarDaysInPeriod * unpaidLeaveDays : 0;
                    break;

                case PayrollCalculationMethod.NightMinutesRate:
                    amount = (component.RateValue ?? 0) * nightMinutes;
                    break;

                case PayrollCalculationMethod.WeekendMinutesRate:
                    amount = (component.RateValue ?? 0) * weekendMinutes;
                    break;

                case PayrollCalculationMethod.HolidayMinutesRate:
                    amount = (component.RateValue ?? 0) * holidayMinutes;
                    break;

                case PayrollCalculationMethod.SourceEventAmount:
                    amount = component.SourceEventType switch
                    {
                        PayrollSourceEventType.CallBackCompensation => callBackCompensation,
                        PayrollSourceEventType.OnCallAllowance => onCallAllowance,
                        _ => 0m
                    };
                    if (component.SourceEventType == PayrollSourceEventType.LeaveEncashment)
                        continue;
                    break;

                default:
                    continue;
            }

            amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);

            if (amount == 0)
                continue;

            lines.Add((component, component.Code, component.Name, component.ComponentType, amount));

            if (component.ComponentType == PayrollComponentType.Earning)
                grossEarningsSoFar += amount;
        }

        // A retroactive/back-pay/salary-adjustment run (spec §55/§48) pays only the DIFFERENCE against
        // what run.AdjustsPayrollRunId already paid this employee for the same period -- never a second
        // full salary. Collapsed into one clearly-labeled "Salary Correction" line rather than restating
        // every individual component's own delta: a signed net-pay delta is unambiguous (positive = more
        // owed, negative = previously overpaid and recovered as a deduction), whereas "is this specific
        // component's delta an Earning or a Deduction" has no single correct answer in general. The full
        // current-data recalculation above and the original payslip it's compared against both stay on
        // file, so HR can still see the per-component breakdown behind the correction if they need it.
        if (run.AdjustsPayrollRunId is not null)
        {
            var originalPayslip = await dbContext.Payslips.AsNoTracking()
                .FirstOrDefaultAsync(p => p.PayrollRunId == run.AdjustsPayrollRunId.Value && p.EmployeeId == employeeId, cancellationToken);

            var recalculatedNetPay = lines.Where(l => l.Type == PayrollComponentType.Earning).Sum(l => l.Amount)
                - lines.Where(l => l.Type == PayrollComponentType.Deduction).Sum(l => l.Amount);
            var originalNetPay = originalPayslip?.NetPay ?? 0m;
            var correctionAmount = Math.Round(recalculatedNetPay - originalNetPay, 2, MidpointRounding.AwayFromZero);

            lines.Clear();

            if (correctionAmount != 0)
            {
                lines.Add((
                    null, "SALARY-CORRECTION",
                    originalPayslip is null
                        ? "Salary Correction (no original payslip on file for the adjusted run/employee)"
                        : "Salary Correction",
                    correctionAmount > 0 ? PayrollComponentType.Earning : PayrollComponentType.Deduction,
                    Math.Abs(correctionAmount)));
            }
        }

        var payslipRepository = unitOfWork.Repository<Payslip>();
        var existingPayslip = await payslipRepository.FirstOrDefaultAsync(
            new PayslipByRunAndEmployeeSpec(run.Id, employeeId), cancellationToken);

        Payslip payslip;
        var isNewPayslip = existingPayslip is null;

        // Loans and Advances (spec §63): populated below (recalculation branch only) so a
        // recalculation (still pre-Lock) can tell "already charged this run" apart from "not yet
        // charged" without re-reading a value this same pass already mutated -- the exact discipline
        // this runner's own class doc-comment already calls out.
        var previousLoanRepaymentAmounts = new Dictionary<Guid, decimal>();

        if (existingPayslip is null)
        {
            payslip = Payslip.Create(run.Id, employeeId, employee.CurrentPositionId, baseSalary, currency);
            await payslipRepository.AddAsync(payslip, cancellationToken);
        }
        else
        {
            if (existingPayslip.Status != PayslipStatus.Calculated)
                return new EmployeeCalculationResult(false, $"Payslip for {employee.Name.FirstName} {employee.Name.LastName} is no longer editable.");

            payslip = existingPayslip;

            var existingLines = await unitOfWork.Repository<PayslipLine>().ListAsync(
                new PayslipLinesByPayslipSpec(payslip.Id), cancellationToken);

            foreach (var existingLine in existingLines)
            {
                if (existingLine.ComponentCodeSnapshot == LoanRepaymentCode
                    && existingLine.ComponentNameSnapshot.Length >= 32
                    && Guid.TryParse(existingLine.ComponentNameSnapshot[^32..], out var existingLoanId))
                {
                    previousLoanRepaymentAmounts[existingLoanId] = existingLine.Amount;
                }

                await unitOfWork.Repository<PayslipLine>().SoftDeleteAsync(existingLine.Id, cancellationToken);
            }
        }

        // Automatically integrate loan/advance installments with payroll (spec §63). The loan's
        // Balance is only ever decremented the first time a given PayrollRun calculates this employee
        // -- see `previousLoanRepaymentAmounts` above -- a later recalculation of the same still-open
        // run reuses the amount already charged instead of double-decrementing a real ledger balance.
        // Ordered client-side after fetching -- SQLite (used by the Application.Tests in-memory harness)
        // does not support an ORDER BY on a DateTimeOffset column at all, unlike Npgsql in production.
        //
        // Skipped entirely for a retroactive/back-pay/adjustment run (AdjustsPayrollRunId set): a loan
        // installment is a standing monthly obligation charged whenever ordinary payroll runs for this
        // employee, not something a correction to a *past* period's worked-time/rate figures should ever
        // re-trigger -- doing so here would decrement the loan's real balance a second time for the same
        // installment, since a brand-new run id never matches `previousLoanRepaymentAmounts`' own-run dedup.
        if (run.AdjustsPayrollRunId is null)
        {
            var activeLoans = (await dbContext.EmployeeLoans.AsNoTracking()
                .Where(l => l.EmployeeId == employeeId && l.Status == LoanStatus.Active && l.Balance > 0)
                .ToListAsync(cancellationToken))
                .OrderBy(l => l.CreatedAt)
                .ToList();

            var loanRepository = unitOfWork.Repository<EmployeeLoan>();

            foreach (var loanSnapshot in activeLoans)
            {
                decimal appliedAmount;

                if (previousLoanRepaymentAmounts.TryGetValue(loanSnapshot.Id, out var previousAmount))
                {
                    appliedAmount = previousAmount;
                }
                else
                {
                    var trackedLoan = await loanRepository.GetByIdAsync(loanSnapshot.Id, cancellationToken);

                    if (trackedLoan is null || trackedLoan.Status != LoanStatus.Active || trackedLoan.Balance <= 0)
                        continue;

                    appliedAmount = trackedLoan.ApplyInstallment(trackedLoan.MonthlyInstallment);
                    loanRepository.Update(trackedLoan);

                    await LoanLedgerPoster.PostAsync(
                        unitOfWork, trackedLoan, LoanLedgerEntryType.Repayment, appliedAmount, run.PayPeriodEnd,
                        "PayrollRun", run.Id, null, cancellationToken);
                }

                lines.Add((null, LoanRepaymentCode, $"Loan Repayment ({loanSnapshot.LoanType}) - {loanSnapshot.Id:N}", PayrollComponentType.Deduction, appliedAmount));
            }
        }

        // Late-arrival minutes draw down the admin-designated leave type's balance instead of docking pay
        // (see the LateMinutesRate no-op above). A day's own RequiredMinutes -- already computed by the
        // Attendance Engine, and the same denominator OvertimeMinutes is measured against -- is the natural
        // "how many minutes make a full day" conversion factor: 8 hours late on an 8-hour required day is a
        // full day, 5 hours late is 5/8 of a day. Skipped for a retroactive/back-pay/adjustment run for the
        // same reason loan installments are: a correction to a past period's rates must never re-trigger a
        // fresh leave deduction for attendance the original run already processed. Idempotent per run via
        // the posted LeaveLedgerEntry's own ReferenceType/ReferenceId (mirroring the loan ledger's own
        // dedup), since a recalculation of the same still-open run must not double-deduct.
        if (run.AdjustsPayrollRunId is null)
        {
            var lateArrivalAlreadyPosted = await dbContext.LeaveLedgerEntries.AsNoTracking()
                .AnyAsync(e => e.EmployeeId == employeeId && e.ReferenceType == LateArrivalReferenceType && e.ReferenceId == run.Id, cancellationToken);

            if (!lateArrivalAlreadyPosted)
            {
                var lateArrivalDayFraction = Math.Round(
                    attendanceRecords
                        .Where(a => a.LateMinutes > 0 && a.RequiredMinutes > 0)
                        .Sum(a => Math.Min(1m, (decimal)a.LateMinutes / a.RequiredMinutes)),
                    2, MidpointRounding.AwayFromZero);

                if (lateArrivalDayFraction > 0)
                {
                    var deductionLeaveType = await dbContext.LeaveTypes.AsNoTracking()
                        .Where(lt => lt.IsActive && lt.IsUsedForLateArrivalDeduction)
                        .OrderBy(lt => lt.Id)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (deductionLeaveType is null)
                    {
                        exceptionParts.Add(
                            $"{employee.Name.FirstName} {employee.Name.LastName} has {lateArrivalDayFraction} day(s) of late-arrival minutes this period, " +
                            "but no leave type is configured to draw them down.");
                    }
                    else
                    {
                        var leavePolicy = await LeavePolicyMatcher.MatchAsync(
                            dbContext, deductionLeaveType.Id, facilityId, employee.EmployeeType, employee.Gender, jobGradeLevel, periodEnd, cancellationToken);

                        if (leavePolicy is null)
                        {
                            exceptionParts.Add(
                                $"{employee.Name.FirstName} {employee.Name.LastName} has {lateArrivalDayFraction} day(s) of late-arrival minutes this period, " +
                                $"but no active leave policy governs {deductionLeaveType.Name} to apply the deduction.");
                        }
                        else
                        {
                            var (leaveBalance, leaveBalanceIsNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(
                                unitOfWork, employeeId, deductionLeaveType.Id, periodEnd.Year, cancellationToken);

                            var appliedDeduction = lateArrivalDayFraction;
                            var projectedRemaining = leaveBalance.RemainingBalance - appliedDeduction;

                            if (projectedRemaining < 0)
                            {
                                appliedDeduction = !leavePolicy.AllowNegativeBalance
                                    ? Math.Max(0, leaveBalance.RemainingBalance)
                                    : leavePolicy.MaxNegativeBalanceDays is not null
                                        ? Math.Max(0, leaveBalance.RemainingBalance + leavePolicy.MaxNegativeBalanceDays.Value)
                                        : appliedDeduction;
                            }

                            if (appliedDeduction < lateArrivalDayFraction)
                            {
                                exceptionParts.Add(
                                    $"{employee.Name.FirstName} {employee.Name.LastName}'s late-arrival deduction was capped at {appliedDeduction} of " +
                                    $"{lateArrivalDayFraction} day(s) by the {deductionLeaveType.Name} leave policy's negative-balance limit.");
                            }

                            if (appliedDeduction > 0)
                            {
                                await LeaveLedgerPoster.PostAsync(
                                    unitOfWork, leaveBalance, leaveBalanceIsNew, LeaveLedgerEntryType.Adjustment, -appliedDeduction, periodEnd,
                                    LateArrivalReferenceType, run.Id,
                                    $"Automatic {deductionLeaveType.Name} deduction for late-arrival minutes during {periodStart:yyyy-MM-dd} to {periodEnd:yyyy-MM-dd}.",
                                    cancellationToken);
                            }
                        }
                    }
                }
            }
        }

        var lineRepository = unitOfWork.Repository<PayslipLine>();
        decimal gross = 0;
        decimal deductions = 0;
        decimal employerContributions = 0;

        foreach (var (component, codeSnapshot, nameSnapshot, componentType, amount) in lines)
        {
            var line = PayslipLine.Create(payslip.Id, component?.Id, codeSnapshot, nameSnapshot, componentType, amount);
            await lineRepository.AddAsync(line, cancellationToken);

            switch (componentType)
            {
                case PayrollComponentType.Earning:
                    gross += amount;
                    break;
                case PayrollComponentType.Deduction:
                    deductions += amount;
                    break;
                case PayrollComponentType.EmployerContribution:
                    employerContributions += amount;
                    break;
            }
        }

        payslip.Recalculate(gross, deductions, employerContributions);

        if (!isNewPayslip)
            payslipRepository.Update(payslip);

        if (unvalidatedOvertimeCount > 0)
            exceptionParts.Add($"{employee.Name.FirstName} {employee.Name.LastName} has {unvalidatedOvertimeCount} unvalidated overtime request(s) this period.");

        return new EmployeeCalculationResult(true, exceptionParts.Count > 0 ? string.Join(" ", exceptionParts) : null);
    }
}
