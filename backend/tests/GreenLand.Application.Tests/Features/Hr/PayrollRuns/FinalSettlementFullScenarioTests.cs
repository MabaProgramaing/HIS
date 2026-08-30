using GreenLand.Application.Features.Hr.Offboarding;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.PayrollRuns;

/// <summary>
/// A full, hand-computed end-to-end <see cref="FinalSettlementCalculator.ComputeAsync"/> scenario for a
/// terminated employee, complementing the existing <c>FinalSettlementCalculatorTests</c> (which isolates only
/// the End-of-Service policy-resolution branch: facility-specific vs. company-wide vs. hardcoded default).
/// This test instead exercises every line of the settlement together against one employee -- outstanding
/// salary since the last actually-paid period, paid-leave encashment, real pending overtime, an active loan's
/// full remaining balance, and the End-of-Service benefit -- reproducing the exact
/// days-per-year x daily-rate x years-of-service math already hand-verified in Phase 18, plus the surrounding
/// lines Phase 18's own test suite did not cover. Every number is chosen so each formula divides evenly
/// (3000/30 = exactly 100.00/day; 3 full completed years against a policy of 30 days/year), so no rounding
/// direction can mask an error.
/// </summary>
public sealed class FinalSettlementFullScenarioTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static readonly DateOnly HireDate = new(2023, 2, 15);
    private static readonly DateOnly LastWorkingDate = new(2026, 2, 15); // exactly 3 completed years after HireDate
    private const decimal BaseSalary = 3000m;

    [Fact]
    public async Task ComputeAsync_FullScenario_EveryLineMatchesHandComputedExpectedValue()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC-FULL", "Facility Full", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit);
        _fixture.DbContext.EndOfServicePolicies.Add(EndOfServicePolicy.Create(facility.Id, new DateOnly(2000, 1, 1), 30m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var position = Position.Create("POS-FULL", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "FULL-SETTLE", PersonName.Create("Test", "FullSettle"), Gender.Female, new DateOnly(1985, 1, 1),
            HireDate, EmployeeType.FullTime, position.Id, 1.0m);

        var contract = EmploymentContract.Create(
            "CTR-FULL-SETTLE", employee.Id, position.Id, ContractType.Permanent, HireDate, null,
            null, null, BaseSalary, null, null, null);
        contract.Activate();

        _fixture.DbContext.AddRange(position, employee, contract);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // The last ordinary run this employee was actually paid through: a 30-day January period, giving a
        // clean 3000 / 30 = 100.00 daily rate.
        var lastPaidRun = PayrollRun.Create("PR-LASTPAID", facility.Id, PayrollRunType.Regular, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 30), null);
        _fixture.DbContext.PayrollRuns.Add(lastPaidRun);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var lastPaidPayslip = Payslip.Create(lastPaidRun.Id, employee.Id, position.Id, BaseSalary);
        lastPaidPayslip.Lock(ytdGrossEarnings: BaseSalary, ytdTotalDeductions: 0m, ytdNetPay: BaseSalary);
        _fixture.DbContext.Payslips.Add(lastPaidPayslip);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Paid leave encashment: 5 remaining days at the 100.00 daily rate = 500.00.
        var vacationLeaveType = LeaveType.Create("VAC", "Vacation", isPaid: true);
        _fixture.DbContext.LeaveTypes.Add(vacationLeaveType);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var leaveBalance = LeaveBalance.Create(employee.Id, vacationLeaveType.Id, LastWorkingDate.Year, openingBalance: 5m);
        _fixture.DbContext.LeaveBalances.Add(leaveBalance);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Pending overtime genuinely not yet paid: dated after the last paid period, before the last working
        // date, priced at 25/hr for 2 hours = 50.00.
        var overtimeRequest = OvertimeRequest.Create(employee.Id, employee.Id, OvertimeType.Planned, new DateOnly(2026, 2, 10), 2m, null);
        overtimeRequest.Approve(employee.Id, null, DateTimeOffset.UtcNow); // ApproverId has a real FK to Employees -- reuse a real employee, not a random Guid
        overtimeRequest.ValidateAgainstAttendance(120, DateTimeOffset.UtcNow);
        _fixture.DbContext.OvertimeRequests.Add(overtimeRequest);

        var overtimeComponent = PayrollComponent.Create(
            "OT", "Overtime", null, PayrollComponentType.Earning, PayrollCalculationMethod.OvertimeHoursRate,
            null, 25m, 10, false, null, null, null);
        _fixture.DbContext.PayrollComponents.Add(overtimeComponent);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // An active loan: settlement takes the entire remaining balance (300.00), not one installment.
        var loan = EmployeeLoan.Create(employee.Id, LoanType.EmployeeLoan, 300m, 0m, 1, new DateOnly(2026, 1, 1), null);
        loan.Approve("HR Officer", DateTimeOffset.UtcNow);
        loan.Disburse(DateTimeOffset.UtcNow);
        _fixture.DbContext.EmployeeLoans.Add(loan);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await FinalSettlementCalculator.ComputeAsync(_fixture.DbContext, employee, LastWorkingDate, CancellationToken.None);

        Assert.Equal(BaseSalary, result.BaseSalary);
        Assert.Equal(100.00m, result.DailyRate); // 3000 / 30
        Assert.Equal(30, result.CalendarDaysInRatePeriod);
        Assert.Equal(new DateOnly(2026, 1, 30), result.PaidThroughDate);

        Assert.Equal(1600.00m, result.OutstandingSalary); // 16 days (Jan 30 -> Feb 15) * 100.00/day
        Assert.Equal(500.00m, result.LeaveEncashment); // 5 remaining days * 100.00/day
        Assert.Equal(50.00m, result.Overtime); // 25/hr * 2h

        Assert.Equal(0m, result.Bonuses);
        Assert.Equal(0m, result.Allowances);
        Assert.Equal(0m, result.Deductions);

        Assert.Equal(3, result.CompletedYearsOfService);
        Assert.Equal(9000.00m, result.EndOfServiceBenefit); // 3 years * 30 days/year * 100.00/day
        Assert.Equal(300.00m, result.Loans); // the loan's entire remaining balance, not one installment

        // 1600 + 500 + 50 + 0 + 0 + 9000 - 300 - 0
        Assert.Equal(10850.00m, result.FinalNetPayment);
    }

    public void Dispose() => _fixture.Dispose();
}
