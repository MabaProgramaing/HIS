using GreenLand.Application.Features.Hr.PayrollRuns;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.CompletePayrollExceptionReview;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.LockPayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.ReversePayrollRun;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.PayrollRuns;

/// <summary>
/// Spec §48 Detailed Payroll Reconciliation and Financial Controls -- a gap-analysis re-audit found this
/// section's own status note had gone stale (it referenced §16 payroll gaps that were already closed) but,
/// once corrected, still named three real residual items. Two of them are covered here:
/// <see cref="PayrollRun.HasExceptions"/> being purely informational (no real gate before exception review
/// could complete), and <see cref="ReversePayrollRunCommandHandler"/> negating payslip lines without
/// re-deriving the loan-repayment/late-arrival-leave-deduction side effects those lines represented. The
/// third (PayrollJournalEntry's own checksum/batch/status) is covered in
/// <c>GeneratePayrollJournalEntryCommandHandlerTests</c> under <c>Features.Hr.PayrollAccounting</c>.
/// </summary>
public sealed class PayrollRunFinancialControlsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _jobId;
    private readonly Guid _orgUnitId;

    public PayrollRunFinancialControlsTests()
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

    private Guid CreateEmployeeWithActiveContract(string code, decimal baseSalary)
    {
        var position = Position.Create($"POS-{code}", _jobId, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            code, PersonName.Create("Test", code), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var contract = EmploymentContract.Create(
            $"CTR-{code}", employee.Id, position.Id, ContractType.Permanent, new DateOnly(2020, 1, 1), null,
            null, null, baseSalary, null, null, null);
        contract.Activate();

        _fixture.DbContext.AddRange(position, employee, contract);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    private PayrollRun CreateAndSaveRun(bool hasExceptions = false)
    {
        var run = PayrollRun.Create($"PR-{Guid.NewGuid():N}", _facilityId, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        run.StartDataCollection();
        run.Calculate(hasExceptions, hasExceptions ? "1 employee has unvalidated overtime request(s) this period." : null);
        run.Validate();
        _fixture.DbContext.PayrollRuns.Add(run);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return run;
    }

    private async Task<Guid> LockRunAsync(Guid runId)
    {
        var run = _fixture.DbContext.PayrollRuns.Single(r => r.Id == runId);
        run.CompleteExceptionReview();
        run.SubmitForApproval();
        run.AdvanceApproval(DateTimeOffset.UtcNow);
        run.AdvanceApproval(DateTimeOffset.UtcNow);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var lockResult = await new LockPayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock)
            .Handle(new LockPayrollRunCommand(runId), CancellationToken.None);
        Assert.True(lockResult.IsSuccess, lockResult.IsFailure ? $"{lockResult.FirstError.Code}: {lockResult.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();
        return runId;
    }

    // ---- §48 item: HasExceptions must be acknowledged before exception review can complete ----

    [Fact]
    public async Task CompleteExceptionReview_NoExceptions_SucceedsWithoutAcknowledgment()
    {
        var run = CreateAndSaveRun(hasExceptions: false);
        var handler = new CompletePayrollExceptionReviewCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new CompletePayrollExceptionReviewCommand(run.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(PayrollRunStatus.ExceptionReview, _fixture.DbContext.PayrollRuns.Single(r => r.Id == run.Id).Status);
    }

    [Fact]
    public async Task CompleteExceptionReview_HasExceptionsWithoutAcknowledgment_Fails()
    {
        var run = CreateAndSaveRun(hasExceptions: true);
        var handler = new CompletePayrollExceptionReviewCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new CompletePayrollExceptionReviewCommand(run.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PayrollRun.ExceptionsNotAcknowledged", result.FirstError.Code);
        Assert.Equal(PayrollRunStatus.Validated, _fixture.DbContext.PayrollRuns.Single(r => r.Id == run.Id).Status);
    }

    [Fact]
    public async Task CompleteExceptionReview_HasExceptionsWithAcknowledgment_Succeeds()
    {
        var run = CreateAndSaveRun(hasExceptions: true);
        var handler = new CompletePayrollExceptionReviewCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new CompletePayrollExceptionReviewCommand(run.Id, AcknowledgeExceptions: true), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Equal(PayrollRunStatus.ExceptionReview, _fixture.DbContext.PayrollRuns.Single(r => r.Id == run.Id).Status);
    }

    // ---- §48 item: reversing a run must credit back the side effects its lines represented ----

    [Fact]
    public async Task Reverse_RunWithLoanRepayment_CreditsLoanBalanceBackAndPostsReversalLedgerEntry()
    {
        var employeeId = CreateEmployeeWithActiveContract("REV-LOAN", baseSalary: 3000m);

        var loan = EmployeeLoan.Create(employeeId, LoanType.EmployeeLoan, 1200m, 0m, 12, new DateOnly(2026, 1, 1), null);
        loan.Approve("HR Officer", DateTimeOffset.UtcNow);
        loan.Disburse(DateTimeOffset.UtcNow);
        _fixture.DbContext.EmployeeLoans.Add(loan);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var run = CreateAndSaveRun();
        var calcResult = await PayrollCalculationRunner.CalculateForEmployeeAsync(_fixture.UnitOfWork, _fixture.DbContext, run, employeeId, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        Assert.True(calcResult.Success, calcResult.ExceptionMessage);
        Assert.Equal(1100.00m, _fixture.DbContext.EmployeeLoans.AsNoTracking().Single(l => l.Id == loan.Id).Balance);

        await LockRunAsync(run.Id);

        var reverseHandler = new ReversePayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock);
        var reverseResult = await reverseHandler.Handle(new ReversePayrollRunCommand(run.Id, "PR-REV-0001", "Issued in error"), CancellationToken.None);

        Assert.True(reverseResult.IsSuccess, reverseResult.IsFailure ? $"{reverseResult.FirstError.Code}: {reverseResult.FirstError.Message}" : null);

        var reloadedLoan = _fixture.DbContext.EmployeeLoans.AsNoTracking().Single(l => l.Id == loan.Id);
        Assert.Equal(1200m, reloadedLoan.Balance); // fully credited back
        Assert.Equal(LoanStatus.Active, reloadedLoan.Status);

        var reversalEntry = Assert.Single(
            _fixture.DbContext.LoanLedgerEntries.AsNoTracking().Where(e => e.LoanId == loan.Id && e.EntryType == LoanLedgerEntryType.Reversal));
        Assert.Equal(100.00m, reversalEntry.Amount);
        Assert.Equal(reverseResult.Value, reversalEntry.ReferenceId);
    }

    [Fact]
    public async Task Reverse_RunWithLateArrivalDeduction_CreditsLeaveBalanceBack()
    {
        var employeeId = CreateEmployeeWithActiveContract("REV-LATE", baseSalary: 3000m);

        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true, isUsedForLateArrivalDeduction: true);
        _fixture.DbContext.LeaveTypes.Add(leaveType);
        var policy = LeavePolicy.Create(
            leaveType.Id, new DateOnly(2020, 1, 1), null, null, null, null,
            annualEntitlementDays: 21m, AccrualFrequency.Annual, accrualAmountPerPeriod: 0m,
            requiresProbationComplete: false, minServiceMonths: null, minRequestDays: null, maxRequestDays: null,
            carryForwardAllowed: false, carryForwardMaxDays: null, expiryMonthsAfterYearEnd: null, requiresAttachmentAboveDays: null,
            requiresHrApproval: false, allowEncashment: false, maxEncashmentDaysPerYear: null,
            allowNegativeBalance: true, maxNegativeBalanceDays: null);
        _fixture.DbContext.LeavePolicies.Add(policy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        await GreenLand.Application.Features.Hr.LeaveBalances.LeaveLedgerPoster.PostOpeningBalanceAsync(
            _fixture.UnitOfWork, employeeId, leaveType.Id, 2026, openingBalance: 10m, new DateOnly(2026, 1, 1), null, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var run = CreateAndSaveRun();

        var attendanceRecord = AttendanceRecord.Create(
            employeeId, new DateOnly(2026, 3, 10),
            new AttendanceCalculationResult(
                null, null, null, WorkingMinutes: 240, RequiredMinutes: 480, LateMinutes: 240, EarlyLeaveMinutes: 0,
                OvertimeMinutes: 0, NightMinutes: 0, WeekendMinutes: 0, HolidayMinutes: 0, BreakMinutes: 0,
                HasMissingPunch: false, IsAbsent: false, IsHoliday: false, IsWeekend: false),
            DateTimeOffset.UtcNow);
        _fixture.DbContext.AttendanceRecords.Add(attendanceRecord);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var calcResult = await PayrollCalculationRunner.CalculateForEmployeeAsync(_fixture.UnitOfWork, _fixture.DbContext, run, employeeId, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        Assert.True(calcResult.Success, calcResult.ExceptionMessage);
        Assert.Equal(9.5m, _fixture.DbContext.LeaveBalances.AsNoTracking().Single(b => b.EmployeeId == employeeId).RemainingBalance);

        await LockRunAsync(run.Id);

        var reverseHandler = new ReversePayrollRunCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberClock);
        var reverseResult = await reverseHandler.Handle(new ReversePayrollRunCommand(run.Id, "PR-REV-0002", "Issued in error"), CancellationToken.None);

        Assert.True(reverseResult.IsSuccess, reverseResult.IsFailure ? $"{reverseResult.FirstError.Code}: {reverseResult.FirstError.Message}" : null);
        Assert.Equal(10m, _fixture.DbContext.LeaveBalances.AsNoTracking().Single(b => b.EmployeeId == employeeId).RemainingBalance);

        var adjustmentEntries = _fixture.DbContext.LeaveLedgerEntries.AsNoTracking()
            .Where(e => e.EmployeeId == employeeId && e.EntryType == LeaveLedgerEntryType.Adjustment).ToList();
        Assert.Equal(2, adjustmentEntries.Count); // the original -0.5 deduction, plus the +0.5 reversal
        Assert.Contains(adjustmentEntries, e => e.Amount == 0.5m && e.ReferenceId == reverseResult.Value);
    }

    public void Dispose() => _fixture.Dispose();
}
