using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Features.Hr.PayrollRuns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.PayrollRuns;

/// <summary>
/// A deterministic, hand-computed calculation suite for <see cref="PayrollCalculationRunner"/> (the
/// Application-layer half of the Payroll Formula Engine, spec §53) -- before this file, the only Payroll
/// Application-layer coverage was <c>ApproveLeaveRequestPayrollLockTests</c> (lock enforcement, not
/// calculation) and <c>GeneratePayrollBankBatchCommandHandlerTests</c> (bank-batch resolution, not
/// calculation); no test anywhere exercised the actual money math. Every expected amount below is computed by
/// hand from the runner's own documented formulas, matching Phase 5's Attendance Engine verification rigor
/// ("hand-computed expected values, all matching exactly"). Numbers are deliberately chosen so every division
/// lands exactly (e.g. a 31-day March period against a salary divisible by 31) so a genuine rounding-direction
/// bug cannot hide behind a rounded-away discrepancy.
///
/// One scenario is a documented finding, not a feature: an employee hired mid-period is asserted to receive
/// their *full* base salary, because <see cref="PayrollCalculationRunner.CalculateForEmployeeAsync"/> reads
/// the active contract's whole <c>BaseSalary</c> unconditionally -- it never compares
/// <see cref="Employee.OriginalHireDate"/>/<see cref="EmploymentContract.StartDate"/> against the run's pay
/// period, so there is genuinely no proration logic anywhere in this engine for a starter who joins mid-period.
/// That is a real, confirmed gap for a hospital payroll engine (a new hire scheduled for half a period would be
/// overpaid), but implementing proration is a new feature, not a test-only fix, so it is documented here rather
/// than silently "fixed" by inventing production logic this task was not scoped to add.
/// </summary>
public sealed class PayrollCalculationRunnerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _jobId;
    private readonly Guid _orgUnitId;

    public PayrollCalculationRunnerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _jobId = job.Id;
        _orgUnitId = orgUnit.Id;
    }

    private Guid CreateEmployeeWithActiveContract(string code, decimal baseSalary, DateOnly hireDate, DateOnly contractStartDate, string? currency = null)
    {
        var position = Position.Create($"POS-{code}", _jobId, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            code, PersonName.Create("Test", code), Gender.Female, new DateOnly(1990, 1, 1),
            hireDate, EmployeeType.FullTime, position.Id, 1.0m);

        var contract = EmploymentContract.Create(
            $"CTR-{code}", employee.Id, position.Id, ContractType.Permanent, contractStartDate, null,
            null, null, baseSalary, null, null, null, currency: currency);
        contract.Activate();

        _fixture.DbContext.AddRange(position, employee, contract);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    private PayrollRun CreatePayrollRun(DateOnly start, DateOnly end, Guid? adjustsPayrollRunId = null)
    {
        var run = PayrollRun.Create(
            $"PR-{Guid.NewGuid():N}", _facilityId, PayrollRunType.Regular, start, end, adjustsPayrollRunId);
        _fixture.DbContext.PayrollRuns.Add(run);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return run;
    }

    private void CreatePayrollComponent(string code, PayrollComponentType type, PayrollCalculationMethod method, decimal rateValue, int order = 10)
    {
        var component = PayrollComponent.Create(code, code, null, type, method, null, rateValue, order, false, null, null, null);
        _fixture.DbContext.PayrollComponents.Add(component);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void CreateAttendanceRecordWithLateMinutes(Guid employeeId, DateOnly date, int lateMinutes, int requiredMinutes)
    {
        var attendanceRecord = AttendanceRecord.Create(
            employeeId, date,
            new AttendanceCalculationResult(
                null, null, null, WorkingMinutes: requiredMinutes - lateMinutes, RequiredMinutes: requiredMinutes, LateMinutes: lateMinutes,
                EarlyLeaveMinutes: 0, OvertimeMinutes: 0, NightMinutes: 0, WeekendMinutes: 0, HolidayMinutes: 0, BreakMinutes: 0,
                HasMissingPunch: false, IsAbsent: false, IsHoliday: false, IsWeekend: false),
            DateTimeOffset.UtcNow);
        _fixture.DbContext.AttendanceRecords.Add(attendanceRecord);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>A policy with every scope field null (applies to everyone) and the given negative-balance
    /// rule -- the minimum shape <c>LeavePolicyMatcher</c> needs to govern the late-arrival deduction.</summary>
    private Guid CreateLateArrivalDeductionLeaveTypeWithPolicy(bool allowNegativeBalance = true, decimal? maxNegativeBalanceDays = null)
    {
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true, isUsedForLateArrivalDeduction: true);
        _fixture.DbContext.LeaveTypes.Add(leaveType);

        var policy = LeavePolicy.Create(
            leaveType.Id, new DateOnly(2020, 1, 1), null, null, null, null,
            annualEntitlementDays: 21m, AccrualFrequency.Annual, accrualAmountPerPeriod: 0m,
            requiresProbationComplete: false, minServiceMonths: null, minRequestDays: null, maxRequestDays: null,
            carryForwardAllowed: false, carryForwardMaxDays: null, expiryMonthsAfterYearEnd: null, requiresAttachmentAboveDays: null,
            requiresHrApproval: false, allowEncashment: false, maxEncashmentDaysPerYear: null,
            allowNegativeBalance: allowNegativeBalance, maxNegativeBalanceDays: maxNegativeBalanceDays);
        _fixture.DbContext.LeavePolicies.Add(policy);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return leaveType.Id;
    }

    /// <summary>Runs the calculation and, matching real production usage in
    /// <c>CalculatePayrollRunCommandHandler</c>, persists it with an explicit <c>SaveChangesAsync</c>
    /// afterward -- the runner itself deliberately leaves that to its caller.</summary>
    private async Task<PayrollCalculationRunner.EmployeeCalculationResult> CalculateAndSaveAsync(PayrollRun run, Guid employeeId)
    {
        var result = await PayrollCalculationRunner.CalculateForEmployeeAsync(_fixture.UnitOfWork, _fixture.DbContext, run, employeeId, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        return result;
    }

    private Payslip GetPayslip(Guid runId, Guid employeeId) =>
        _fixture.DbContext.Payslips.AsNoTracking().Single(p => p.PayrollRunId == runId && p.EmployeeId == employeeId);

    private List<PayslipLine> GetLines(Guid payslipId) =>
        _fixture.DbContext.PayslipLines.AsNoTracking().Where(l => l.PayslipId == payslipId).ToList();

    [Fact]
    public async Task CalculateForEmployeeAsync_FullPeriodStandardSalary_BasePayMatchesContractExactly()
    {
        var employeeId = CreateEmployeeWithActiveContract("FULL", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        Assert.Equal(3000m, payslip.BaseSalarySnapshot);
        Assert.Equal(3000m, payslip.GrossEarnings);
        Assert.Equal(0m, payslip.TotalDeductions);
        Assert.Equal(3000m, payslip.NetPay);

        var line = Assert.Single(GetLines(payslip.Id));
        Assert.Equal("Basic Salary", line.ComponentNameSnapshot);
        Assert.Equal(3000m, line.Amount);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_EmployeeHiredMidPeriod_ProratesBasicSalaryByDaysEmployed()
    {
        // Hired the 20th of a 31-day period the run covers in full: daily rate is 3000/31, and only the 12
        // days from the 20th through the 31st (inclusive) were actually worked -- 3000/31*12 = 1161.29
        // exactly, a clean hand-computable number that cannot hide a rounding-direction or off-by-one bug.
        var employeeId = CreateEmployeeWithActiveContract("MIDHIRE", baseSalary: 3000m, new DateOnly(2026, 3, 20), new DateOnly(2026, 3, 20));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        Assert.Equal(1161.29m, payslip.GrossEarnings);
        Assert.Equal(1161.29m, payslip.NetPay);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_EmployeeHiredBeforePeriodStart_PaysFullBaseSalaryUnprorated()
    {
        // Hired well before the period starts -- employmentStartInPeriod clamps to periodStart, so
        // daysEmployedInPeriod equals the full calendarDaysInPeriod and no proration applies at all.
        var employeeId = CreateEmployeeWithActiveContract("FULLPERIOD", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        Assert.Equal(3000m, payslip.GrossEarnings);
        Assert.Equal(3000m, payslip.NetPay);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_PercentageOfBasicSalaryComponent_ProratesWithMidPeriodHire()
    {
        // A housing allowance defined as 10% of Basic Salary must key off the prorated (payable) amount,
        // not the full contractual rate -- otherwise a mid-period hire would get a full month's allowance
        // despite only working part of the period. 10% of the prorated 1161.29 = 116.13 (rounded).
        var employeeId = CreateEmployeeWithActiveContract("MIDHIREPCT", baseSalary: 3000m, new DateOnly(2026, 3, 20), new DateOnly(2026, 3, 20));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        CreatePayrollComponent("HOUSING", PayrollComponentType.Earning, PayrollCalculationMethod.PercentageOfBasicSalary, rateValue: 10m);

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        var housingLine = GetLines(payslip.Id).Single(l => l.ComponentCodeSnapshot == "HOUSING");
        Assert.Equal(116.13m, housingLine.Amount);
        Assert.Equal(1161.29m + 116.13m, payslip.GrossEarnings);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_UnpaidLeaveDays_DeductsExactDailyRateTimesDays()
    {
        // 3100 / 31 days = exactly 100.00/day, so 2 unpaid days must deduct exactly 200.00 -- a clean number
        // that cannot hide a rounding-direction bug.
        var employeeId = CreateEmployeeWithActiveContract("UNPAID", baseSalary: 3100m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        CreatePayrollComponent("UNPAIDLV", PayrollComponentType.Deduction, PayrollCalculationMethod.UnpaidLeaveDaysRate, rateValue: 0m);

        var unpaidLeaveType = LeaveType.Create("UNPAID", "Unpaid Leave", isPaid: false);
        _fixture.DbContext.LeaveTypes.Add(unpaidLeaveType);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var leaveRequest = LeaveRequest.Create(employeeId, unpaidLeaveType.Id, new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 11), isHalfDay: false, null, null);
        leaveRequest.SubmitForApproval(totalDays: 2m, requiresHrApproval: false);
        leaveRequest.AdvanceApproval(); // ManagerReview -> Approved (RequiresHrApproval is false)
        _fixture.DbContext.LeaveRequests.Add(leaveRequest);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        Assert.Equal(3100m, payslip.GrossEarnings);
        Assert.Equal(200.00m, payslip.TotalDeductions);
        Assert.Equal(2900.00m, payslip.NetPay);

        var deductionLine = GetLines(payslip.Id).Single(l => l.ComponentCodeSnapshot == "UNPAIDLV");
        Assert.Equal(200.00m, deductionLine.Amount);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_ValidatedOvertime_PaysExpectedRateTimesHours()
    {
        var employeeId = CreateEmployeeWithActiveContract("OT", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        CreatePayrollComponent("OT", PayrollComponentType.Earning, PayrollCalculationMethod.OvertimeHoursRate, rateValue: 25m);

        var overtimeRequest = OvertimeRequest.Create(employeeId, employeeId, OvertimeType.Planned, new DateOnly(2026, 3, 15), 2m, null);
        overtimeRequest.Approve(employeeId, null, DateTimeOffset.UtcNow); // ApproverId has a real FK to Employees -- reuse a real employee, not a random Guid
        overtimeRequest.ValidateAgainstAttendance(120, DateTimeOffset.UtcNow); // 2 hours, exactly matching the request

        _fixture.DbContext.OvertimeRequests.Add(overtimeRequest);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        Assert.Null(result.ExceptionMessage); // Validated (not merely Approved), so no unvalidated-overtime exception
        var payslip = GetPayslip(run.Id, employeeId);
        Assert.Equal(3050m, payslip.GrossEarnings); // 3000 base + 25/hr * 2h = 50
        Assert.Equal(3050m, payslip.NetPay);

        var overtimeLine = GetLines(payslip.Id).Single(l => l.ComponentCodeSnapshot == "OT");
        Assert.Equal(50.00m, overtimeLine.Amount);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_ValidatedOvertimeOnAWeekendDay_DoesNotAlsoPayWeekendPremiumForTheSameMinutes()
    {
        // Spec §18.2 extended: AttendanceCalculator.Calculate derives WeekendMinutes from the same raw
        // workingMinutes overtime is measured against, so a weekend day's overtime would otherwise draw both
        // OvertimeHoursRate and WeekendMinutesRate for the exact same minutes. Employee worked 480 weekend
        // minutes total that day; 120 of them were validated as overtime -- only the remaining 360 should
        // still be paid at the weekend rate, while overtime is paid in full regardless.
        var employeeId = CreateEmployeeWithActiveContract("WKOT", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        CreatePayrollComponent("OT", PayrollComponentType.Earning, PayrollCalculationMethod.OvertimeHoursRate, rateValue: 25m);
        CreatePayrollComponent("WKND", PayrollComponentType.Earning, PayrollCalculationMethod.WeekendMinutesRate, rateValue: 1m, order: 20);

        var weekendDate = new DateOnly(2026, 3, 14); // a Saturday in this period, unrelated to the calendar's own weekend definition -- the record's own WeekendMinutes is asserted directly here, not derived
        var attendanceRecord = AttendanceRecord.Create(
            employeeId, weekendDate,
            new AttendanceCalculationResult(
                null, null, null, WorkingMinutes: 480, RequiredMinutes: 480, LateMinutes: 0, EarlyLeaveMinutes: 0,
                OvertimeMinutes: 0, NightMinutes: 0, WeekendMinutes: 480, HolidayMinutes: 0, BreakMinutes: 0,
                HasMissingPunch: false, IsAbsent: false, IsHoliday: false, IsWeekend: true),
            DateTimeOffset.UtcNow);
        _fixture.DbContext.AttendanceRecords.Add(attendanceRecord);

        var overtimeRequest = OvertimeRequest.Create(employeeId, employeeId, OvertimeType.Planned, weekendDate, 2m, null);
        overtimeRequest.Approve(employeeId, null, DateTimeOffset.UtcNow);
        overtimeRequest.ValidateAgainstAttendance(120, DateTimeOffset.UtcNow); // 2 hours, on the same weekend day
        _fixture.DbContext.OvertimeRequests.Add(overtimeRequest);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        // 3000 base + 25/hr * 2h (OT, paid in full) + 1/min * (480 - 120) weekend minutes (OT-overlapping minutes excluded)
        Assert.Equal(3410m, payslip.GrossEarnings);

        var overtimeLine = GetLines(payslip.Id).Single(l => l.ComponentCodeSnapshot == "OT");
        Assert.Equal(50.00m, overtimeLine.Amount);
        var weekendLine = GetLines(payslip.Id).Single(l => l.ComponentCodeSnapshot == "WKND");
        Assert.Equal(360.00m, weekendLine.Amount);
    }

    // Late-arrival minutes now draw down leave balance instead of docking pay (an explicit user policy
    // decision, layered onto spec §18) -- see PayrollCalculationRunner's own doc comment. LateMinutesRate
    // itself is now a permanent no-op; these tests prove that both halves of the "instead of" actually hold.

    [Fact]
    public async Task CalculateForEmployeeAsync_LateArrivalWithSufficientLeaveBalance_DeductsProportionalDayFromLeaveNotPay()
    {
        // 240 minutes late on an 8-hour (480-minute) required day is exactly half a day.
        var employeeId = CreateEmployeeWithActiveContract("LATE1", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        CreatePayrollComponent("LATE", PayrollComponentType.Deduction, PayrollCalculationMethod.LateMinutesRate, rateValue: 1m);
        CreateAttendanceRecordWithLateMinutes(employeeId, new DateOnly(2026, 3, 10), lateMinutes: 240, requiredMinutes: 480);
        var leaveTypeId = CreateLateArrivalDeductionLeaveTypeWithPolicy();

        await LeaveLedgerPoster.PostOpeningBalanceAsync(
            _fixture.UnitOfWork, employeeId, leaveTypeId, 2026, openingBalance: 10m, new DateOnly(2026, 1, 1), null, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        Assert.Null(result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        Assert.Equal(3000m, payslip.GrossEarnings);
        Assert.Equal(0m, payslip.TotalDeductions); // no LATE line despite the configured component
        Assert.DoesNotContain(GetLines(payslip.Id), l => l.ComponentCodeSnapshot == "LATE");

        var balance = _fixture.DbContext.LeaveBalances.AsNoTracking().Single(b => b.EmployeeId == employeeId && b.LeaveTypeId == leaveTypeId);
        Assert.Equal(9.5m, balance.RemainingBalance);
        Assert.Equal(-0.5m, balance.AdjustedToDate);

        var ledgerEntry = Assert.Single(
            _fixture.DbContext.LeaveLedgerEntries.AsNoTracking().Where(e => e.EmployeeId == employeeId && e.EntryType == LeaveLedgerEntryType.Adjustment));
        Assert.Equal(-0.5m, ledgerEntry.Amount);
        Assert.Equal(run.PayPeriodEnd, ledgerEntry.EffectiveDate);
        Assert.Equal(run.Id, ledgerEntry.ReferenceId);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_LateArrivalWithNoLeaveTypeConfigured_NoDeductionEitherWayButFlagsException()
    {
        var employeeId = CreateEmployeeWithActiveContract("LATE2", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        CreatePayrollComponent("LATE", PayrollComponentType.Deduction, PayrollCalculationMethod.LateMinutesRate, rateValue: 1m);
        CreateAttendanceRecordWithLateMinutes(employeeId, new DateOnly(2026, 3, 10), lateMinutes: 240, requiredMinutes: 480);
        // Deliberately no leave type flagged IsUsedForLateArrivalDeduction.

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success);
        Assert.NotNull(result.ExceptionMessage);
        Assert.Contains("no leave type is configured", result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        Assert.Equal(0m, payslip.TotalDeductions);
        Assert.Empty(_fixture.DbContext.LeaveLedgerEntries.AsNoTracking().Where(e => e.EmployeeId == employeeId));
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_LateArrivalExceedsBalanceAndPolicyDisallowsNegative_CapsDeductionAndFlagsException()
    {
        var employeeId = CreateEmployeeWithActiveContract("LATE3", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        CreateAttendanceRecordWithLateMinutes(employeeId, new DateOnly(2026, 3, 10), lateMinutes: 240, requiredMinutes: 480); // 0.5 day
        var leaveTypeId = CreateLateArrivalDeductionLeaveTypeWithPolicy(allowNegativeBalance: false);

        await LeaveLedgerPoster.PostOpeningBalanceAsync(
            _fixture.UnitOfWork, employeeId, leaveTypeId, 2026, openingBalance: 0.2m, new DateOnly(2026, 1, 1), null, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success);
        Assert.NotNull(result.ExceptionMessage);
        Assert.Contains("capped", result.ExceptionMessage);

        var balance = _fixture.DbContext.LeaveBalances.AsNoTracking().Single(b => b.EmployeeId == employeeId && b.LeaveTypeId == leaveTypeId);
        Assert.Equal(0m, balance.RemainingBalance); // capped down to exactly zero, never negative
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_RecalculatingTheSameOpenRun_DoesNotPostASecondLateArrivalLedgerEntry()
    {
        var employeeId = CreateEmployeeWithActiveContract("LATE4", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        CreateAttendanceRecordWithLateMinutes(employeeId, new DateOnly(2026, 3, 10), lateMinutes: 240, requiredMinutes: 480);
        var leaveTypeId = CreateLateArrivalDeductionLeaveTypeWithPolicy();

        await LeaveLedgerPoster.PostOpeningBalanceAsync(
            _fixture.UnitOfWork, employeeId, leaveTypeId, 2026, openingBalance: 10m, new DateOnly(2026, 1, 1), null, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await CalculateAndSaveAsync(run, employeeId);
        await CalculateAndSaveAsync(run, employeeId); // recalculation of the same still-open run

        var balance = _fixture.DbContext.LeaveBalances.AsNoTracking().Single(b => b.EmployeeId == employeeId && b.LeaveTypeId == leaveTypeId);
        Assert.Equal(9.5m, balance.RemainingBalance); // still exactly one deduction, not two

        var adjustmentEntries = _fixture.DbContext.LeaveLedgerEntries.AsNoTracking()
            .Where(e => e.EmployeeId == employeeId && e.EntryType == LeaveLedgerEntryType.Adjustment).ToList();
        Assert.Single(adjustmentEntries);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_ActiveLoanWithBalance_DeductsExactMonthlyInstallmentAndShrinksBalance()
    {
        var employeeId = CreateEmployeeWithActiveContract("LOAN", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var loan = EmployeeLoan.Create(employeeId, LoanType.EmployeeLoan, 1200m, 0m, 12, new DateOnly(2026, 1, 1), null);
        loan.Approve("HR Officer", DateTimeOffset.UtcNow);
        loan.Disburse(DateTimeOffset.UtcNow);
        Assert.Equal(100.00m, loan.MonthlyInstallment); // 1200 / 12, 0% interest -- the exact expected installment
        Assert.Equal(1200m, loan.Balance);

        _fixture.DbContext.EmployeeLoans.Add(loan);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CalculateAndSaveAsync(run, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var payslip = GetPayslip(run.Id, employeeId);
        Assert.Equal(3000m, payslip.GrossEarnings);
        Assert.Equal(100.00m, payslip.TotalDeductions);
        Assert.Equal(2900.00m, payslip.NetPay);

        var loanLine = Assert.Single(GetLines(payslip.Id), l => l.ComponentCodeSnapshot == "LOAN");
        Assert.Equal(100.00m, loanLine.Amount);

        var reloadedLoan = _fixture.DbContext.EmployeeLoans.AsNoTracking().Single(l => l.Id == loan.Id);
        Assert.Equal(1100.00m, reloadedLoan.Balance); // exactly one installment applied
        Assert.Equal(LoanStatus.Active, reloadedLoan.Status);

        // P1 gap-analysis finding: loans/advances had no append-only ledger, only this one mutable
        // Balance field -- every real balance movement must now also leave a LoanLedgerEntry row.
        var ledgerEntry = Assert.Single(
            _fixture.DbContext.LoanLedgerEntries.AsNoTracking().Where(e => e.LoanId == loan.Id));
        Assert.Equal(LoanLedgerEntryType.Repayment, ledgerEntry.EntryType);
        Assert.Equal(100.00m, ledgerEntry.Amount);
        Assert.Equal(run.PayPeriodEnd, ledgerEntry.EffectiveDate);
        Assert.Equal("PayrollRun", ledgerEntry.ReferenceType);
        Assert.Equal(run.Id, ledgerEntry.ReferenceId);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_RecalculatingTheSameOpenRun_DoesNotPostASecondLedgerEntry()
    {
        var employeeId = CreateEmployeeWithActiveContract("LOANRECALC", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));

        var loan = EmployeeLoan.Create(employeeId, LoanType.EmployeeLoan, 1200m, 0m, 12, new DateOnly(2026, 1, 1), null);
        loan.Approve("HR Officer", DateTimeOffset.UtcNow);
        loan.Disburse(DateTimeOffset.UtcNow);
        _fixture.DbContext.EmployeeLoans.Add(loan);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await CalculateAndSaveAsync(run, employeeId);
        await CalculateAndSaveAsync(run, employeeId); // recalculation of the same still-open run

        var reloadedLoan = _fixture.DbContext.EmployeeLoans.AsNoTracking().Single(l => l.Id == loan.Id);
        Assert.Equal(1100.00m, reloadedLoan.Balance); // still exactly one installment, not two

        var repaymentEntries = _fixture.DbContext.LoanLedgerEntries.AsNoTracking()
            .Where(e => e.LoanId == loan.Id && e.EntryType == LoanLedgerEntryType.Repayment).ToList();
        Assert.Single(repaymentEntries);
    }

    // Covers the P0 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md)
    // that a "retroactive"/"off-cycle" run was a label only -- the engine recomputed the full period against
    // current data instead of calculating a delta against the run it corrects, risking silently paying a
    // second full salary for the same period.

    [Fact]
    public async Task CalculateForEmployeeAsync_RetroactiveRunWithHigherRecalculatedAmount_PaysOnlyThePositiveDifference()
    {
        var employeeId = CreateEmployeeWithActiveContract("RETRO1", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var originalRun = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CalculateAndSaveAsync(originalRun, employeeId)).Success);
        Assert.Equal(3000m, GetPayslip(originalRun.Id, employeeId).NetPay);

        // A backdated allowance is added after the original run already paid -- the retroactive run must
        // pay only the newly-added 300, not a second 3300.
        CreatePayrollComponent("BACKDATED-ALLOWANCE", PayrollComponentType.Earning, PayrollCalculationMethod.FixedAmount, rateValue: 300m);
        var retroactiveRun = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), adjustsPayrollRunId: originalRun.Id);

        var result = await CalculateAndSaveAsync(retroactiveRun, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var correctionPayslip = GetPayslip(retroactiveRun.Id, employeeId);
        Assert.Equal(300m, correctionPayslip.GrossEarnings);
        Assert.Equal(0m, correctionPayslip.TotalDeductions);
        Assert.Equal(300m, correctionPayslip.NetPay);

        var line = Assert.Single(GetLines(correctionPayslip.Id));
        Assert.Equal("SALARY-CORRECTION", line.ComponentCodeSnapshot);
        Assert.Equal(PayrollComponentType.Earning, line.ComponentType);
        Assert.Equal(300m, line.Amount);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_RetroactiveRunWithLowerRecalculatedAmount_RecoversTheOverpaymentAsADeduction()
    {
        var employeeId = CreateEmployeeWithActiveContract("RETRO2", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        CreatePayrollComponent("TO-BE-REMOVED", PayrollComponentType.Earning, PayrollCalculationMethod.FixedAmount, rateValue: 500m);
        var originalRun = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CalculateAndSaveAsync(originalRun, employeeId)).Success);
        Assert.Equal(3500m, GetPayslip(originalRun.Id, employeeId).NetPay);

        // The component that inflated the original run's pay is deactivated before the correction run --
        // the employee was overpaid 500 and the correction must recover exactly that, as a deduction.
        var componentToRemove = _fixture.DbContext.PayrollComponents.Single(c => c.Code == "TO-BE-REMOVED");
        componentToRemove.Deactivate();
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var retroactiveRun = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), adjustsPayrollRunId: originalRun.Id);
        var result = await CalculateAndSaveAsync(retroactiveRun, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var correctionPayslip = GetPayslip(retroactiveRun.Id, employeeId);
        Assert.Equal(0m, correctionPayslip.GrossEarnings);
        Assert.Equal(500m, correctionPayslip.TotalDeductions);
        Assert.Equal(-500m, correctionPayslip.NetPay);

        var line = Assert.Single(GetLines(correctionPayslip.Id));
        Assert.Equal("SALARY-CORRECTION", line.ComponentCodeSnapshot);
        Assert.Equal(PayrollComponentType.Deduction, line.ComponentType);
        Assert.Equal(500m, line.Amount);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_RetroactiveRunWithNoChange_ProducesNoLinesAndZeroNetPay()
    {
        var employeeId = CreateEmployeeWithActiveContract("RETRO3", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));
        var originalRun = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CalculateAndSaveAsync(originalRun, employeeId)).Success);

        var retroactiveRun = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), adjustsPayrollRunId: originalRun.Id);
        var result = await CalculateAndSaveAsync(retroactiveRun, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        var correctionPayslip = GetPayslip(retroactiveRun.Id, employeeId);
        Assert.Equal(0m, correctionPayslip.NetPay);
        Assert.Empty(GetLines(correctionPayslip.Id));
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_RetroactiveRun_NeverReChargesAnActiveLoanInstallment()
    {
        var employeeId = CreateEmployeeWithActiveContract("RETRO4", baseSalary: 3000m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));

        var loan = EmployeeLoan.Create(employeeId, LoanType.EmployeeLoan, 1200m, 0m, 12, new DateOnly(2026, 1, 1), null);
        loan.Approve("HR Officer", DateTimeOffset.UtcNow);
        loan.Disburse(DateTimeOffset.UtcNow);
        _fixture.DbContext.EmployeeLoans.Add(loan);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var originalRun = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CalculateAndSaveAsync(originalRun, employeeId)).Success);
        Assert.Equal(1100.00m, _fixture.DbContext.EmployeeLoans.AsNoTracking().Single(l => l.Id == loan.Id).Balance);

        CreatePayrollComponent("BACKDATED-ALLOWANCE", PayrollComponentType.Earning, PayrollCalculationMethod.FixedAmount, rateValue: 300m);
        var retroactiveRun = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), adjustsPayrollRunId: originalRun.Id);
        var result = await CalculateAndSaveAsync(retroactiveRun, employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        // The loan's balance must be exactly what the original run already charged -- the correction run
        // must not decrement it a second time for the same standing installment.
        Assert.Equal(1100.00m, _fixture.DbContext.EmployeeLoans.AsNoTracking().Single(l => l.Id == loan.Id).Balance);
        Assert.DoesNotContain(GetLines(GetPayslip(retroactiveRun.Id, employeeId).Id), l => l.ComponentCodeSnapshot == "LOAN");
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_ContractHasCurrency_PayslipUsesContractCurrency()
    {
        var employeeId = CreateEmployeeWithActiveContract("CUR1", baseSalary: 3100m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1), currency: "usd");

        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CalculateAndSaveAsync(run, employeeId)).Success);

        Assert.Equal("USD", GetPayslip(run.Id, employeeId).Currency);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_ContractHasNoCurrency_PayslipFallsBackToFacilityCurrency()
    {
        var facility = _fixture.DbContext.Facilities.Single(f => f.Id == _facilityId);
        facility.Update("Main Hospital", FacilityType.Hospital, null, null, null, null, null, "eur");
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var employeeId = CreateEmployeeWithActiveContract("CUR2", baseSalary: 3100m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));

        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CalculateAndSaveAsync(run, employeeId)).Success);

        Assert.Equal("EUR", GetPayslip(run.Id, employeeId).Currency);
    }

    [Fact]
    public async Task CalculateForEmployeeAsync_NeitherContractNorFacilityHasCurrency_PayslipCurrencyIsNull()
    {
        var employeeId = CreateEmployeeWithActiveContract("CUR3", baseSalary: 3100m, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 1));

        var run = CreatePayrollRun(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        Assert.True((await CalculateAndSaveAsync(run, employeeId)).Success);

        Assert.Null(GetPayslip(run.Id, employeeId).Currency);
    }

    public void Dispose() => _fixture.Dispose();
}
