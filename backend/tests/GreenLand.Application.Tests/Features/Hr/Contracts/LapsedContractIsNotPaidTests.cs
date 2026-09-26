using GreenLand.Application.Features.Hr.Offboarding;
using GreenLand.Application.Features.Hr.PayrollRuns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.Contracts;

/// <summary>
/// A fixed-term contract that has run out is not paid, and does not set end-of-service (HIS-233).
///
/// <para>
/// <b>What was wrong.</b> Nothing in the solution sets <c>ContractStatus.Expired</c> —
/// <c>EmploymentContract.MarkExpired()</c> is defined and has <b>no caller anywhere</b>, and the only other
/// assignment of that status is inside the method itself. So a fixed term that simply ran out while the
/// employee stayed remains <c>Active</c> for ever, and both money paths selected on status alone:
/// <c>PayrollCalculationRunner</c> kept paying it, and <c>FinalSettlementCalculator</c> computed
/// end-of-service from its <c>BaseSalary</c>.
/// </para>
///
/// <para>
/// <b>No status is flipped, and that is deliberate.</b> HIS-212 examined exactly this entity and recorded
/// <i>"NO JOB — the flip is dangerous"</i>, because <c>Status == Active</c> is read in 22 files and moving the
/// ground under all of them to fix two is the wrong trade. The fix is a date predicate at the two reads that
/// spend money; every one of those 22 files is untouched.
/// </para>
///
/// <para>
/// <b>The predicate is not invented here.</b> <c>WorkforceCostingCalculator.cs:126</c> and
/// <c>WorkforcePlanningCalculator.cs:66</c> already answer this question with a <b>period overlap</b> —
/// status AND <c>start &lt;= periodEnd</c> AND (<c>end == null</c> OR <c>end &gt;= periodStart</c>) — so that
/// shape is applied rather than a new one. Bounding the start as well as the end is what also excludes a
/// <b>future-dated</b> contract, a case a simple "has not ended yet" test lets through.
/// </para>
/// </summary>
public sealed class LapsedContractIsNotPaidTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _facilityId;
    private readonly Guid _jobId;
    private readonly Guid _orgUnitId;

    private static readonly DateOnly PeriodStart = new(2026, 6, 1);
    private static readonly DateOnly PeriodEnd = new(2026, 6, 30);

    public LapsedContractIsNotPaidTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("RN", "Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Ward", OrgUnitType.Department);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityId = facility.Id;
        _jobId = job.Id;
        _orgUnitId = orgUnit.Id;
    }

    // ---- payroll -----------------------------------------------------------------------------------

    [Fact]
    public async Task AFixedTermThatRanOutBeforeThePeriod_IsNotPaid()
    {
        // The defect, as a payslip: the term ended in April and the June run still found it, because
        // nothing had moved its status off Active and nothing looked at the date.
        var employeeId = await EmployeeWithContractAsync("LAPSED", new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 30));

        var result = await RunPayrollAsync(employeeId);

        Assert.False(result.Success);
        Assert.Contains("no active contract with a base salary", result.ExceptionMessage!, StringComparison.Ordinal);
        Assert.Empty(await _fixture.DbContext.Payslips.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task AnOpenEndedContract_IsStillPaid()
    {
        // The control that matters most. EndDate == null is open-ended and Active is correct for it
        // indefinitely; a guard that stopped paying these would be a far worse defect than the one fixed.
        var employeeId = await EmployeeWithContractAsync("OPEN", new DateOnly(2026, 1, 1), endDate: null);

        var result = await RunPayrollAsync(employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        Assert.Single(await _fixture.DbContext.Payslips.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task AFixedTermStillRunning_IsStillPaid()
    {
        var employeeId = await EmployeeWithContractAsync("FUTURE-END", new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1));

        var result = await RunPayrollAsync(employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
        Assert.Single(await _fixture.DbContext.Payslips.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task AFixedTermEndingInsideThePeriod_IsStillPaid()
    {
        // The boundary that decides overlap-versus-point: a term ending on the 15th of the month overlaps
        // the June run and must be paid for the part of it that was worked. Paying nothing would be a
        // regression dressed up as a fix.
        var employeeId = await EmployeeWithContractAsync("MID", new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 15));

        var result = await RunPayrollAsync(employeeId);

        Assert.True(result.Success, result.ExceptionMessage);
    }

    [Fact]
    public async Task AContractThatHasNotStartedYet_IsNotPaid()
    {
        // What the START bound buys, and the reason the shipped overlap form was copied rather than a
        // simple "has not ended" test: a contract beginning in July is not payable in June.
        var employeeId = await EmployeeWithContractAsync("NOT-YET", new DateOnly(2026, 7, 1), new DateOnly(2027, 7, 1));

        var result = await RunPayrollAsync(employeeId);

        Assert.False(result.Success);
    }

    // ---- final settlement --------------------------------------------------------------------------

    [Fact]
    public async Task AFixedTermThatRanOutBeforeTheLastWorkingDay_SetsNoEndOfService()
    {
        // The same defect in the settlement: end-of-service was computed from the BaseSalary of a contract
        // that had already lapsed. A settlement is as of one day, so the overlap collapses to a point.
        var employeeId = await EmployeeWithContractAsync("SETTLE-LAPSED", new DateOnly(2024, 1, 1), new DateOnly(2026, 4, 30));
        var employee = await _fixture.DbContext.Employees.AsNoTracking().SingleAsync(e => e.Id == employeeId);

        var settlement = await FinalSettlementCalculator.ComputeAsync(
            _fixture.DbContext, employee, new DateOnly(2026, 6, 30), CancellationToken.None);

        // baseSalary falls back to 0m when no contract is selected, so end-of-service is 0 rather than a
        // figure derived from a contract that had expired two months earlier.
        Assert.Equal(0m, settlement.EndOfServiceBenefit);
        Assert.Equal(0m, settlement.BaseSalary);
    }

    [Fact]
    public async Task AnOpenEndedContract_StillSetsEndOfService()
    {
        var employeeId = await EmployeeWithContractAsync("SETTLE-OPEN", new DateOnly(2024, 1, 1), endDate: null);
        var employee = await _fixture.DbContext.Employees.AsNoTracking().SingleAsync(e => e.Id == employeeId);

        var settlement = await FinalSettlementCalculator.ComputeAsync(
            _fixture.DbContext, employee, new DateOnly(2026, 6, 30), CancellationToken.None);

        Assert.True(settlement.EndOfServiceBenefit > 0m, "an open-ended contract must still settle");
    }

    [Fact]
    public async Task AFixedTermRunningOnTheLastWorkingDay_StillSetsEndOfService()
    {
        // The inclusive boundary: a term ending exactly on the last working day is the contract to settle
        // against, not one to ignore.
        var employeeId = await EmployeeWithContractAsync("SETTLE-EXACT", new DateOnly(2024, 1, 1), new DateOnly(2026, 6, 30));
        var employee = await _fixture.DbContext.Employees.AsNoTracking().SingleAsync(e => e.Id == employeeId);

        var settlement = await FinalSettlementCalculator.ComputeAsync(
            _fixture.DbContext, employee, new DateOnly(2026, 6, 30), CancellationToken.None);

        Assert.True(settlement.EndOfServiceBenefit > 0m, "a term ending on the last working day must settle");
    }

    // ---- fixture -----------------------------------------------------------------------------------

    private async Task<Guid> EmployeeWithContractAsync(string code, DateOnly startDate, DateOnly? endDate)
    {
        var position = Position.Create($"POS-{code}", _jobId, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            code, PersonName.Create("Test", code), Gender.Female, new DateOnly(1990, 1, 1),
            startDate, EmployeeType.FullTime, position.Id, 1.0m);

        // Fixed-term where there is an end date, permanent where there is not -- the two shapes the
        // predicate has to tell apart.
        var contract = EmploymentContract.Create(
            $"CTR-{code}", employee.Id, position.Id,
            endDate is null ? ContractType.Permanent : ContractType.FixedTerm,
            startDate, endDate, null, null, 12_000m, null, null, null);

        contract.Activate();

        // Activate() is the only thing that sets Active, and it is what every real contract goes through.
        // Nothing then moves it off Active -- which is the whole defect, so the fixture must not either.
        Assert.Equal(ContractStatus.Active, contract.Status);

        _fixture.DbContext.AddRange(position, employee, contract);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    private async Task<PayrollCalculationRunner.EmployeeCalculationResult> RunPayrollAsync(Guid employeeId)
    {
        var run = PayrollRun.Create(
            $"PR-{Guid.NewGuid():N}", _facilityId, PayrollRunType.Regular, PeriodStart, PeriodEnd, null);

        _fixture.DbContext.PayrollRuns.Add(run);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await PayrollCalculationRunner.CalculateForEmployeeAsync(
            _fixture.UnitOfWork, _fixture.DbContext, run, employeeId, CancellationToken.None);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return result;
    }

    public void Dispose() => _fixture.Dispose();
}
