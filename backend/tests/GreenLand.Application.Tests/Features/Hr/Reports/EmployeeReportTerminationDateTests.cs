using GreenLand.Application.Features.Hr.Reports;
using GreenLand.Application.Features.Hr.Reports.Queries.GetEmployeeReport;
using GreenLand.Application.Features.Hr.WorkforcePlanning;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.Reports;

/// <summary>
/// When an employee left is <see cref="OffboardingCase.LastWorkingDate"/>, not the row's last-modified
/// timestamp (HIS-213).
///
/// <para>
/// <b>What the code used to say about itself.</b> <c>GetEmployeeReportQueryHandler</c> documented that
/// Terminations <i>"uses AuditableEntity.UpdatedAt as the termination-date signal since no dedicated
/// termination-date field exists yet (Offboarding is a later phase, per the roadmap)"</i>, and
/// <c>WorkforcePlanningCalculator</c> repeated it — <i>"the only termination-date signal this build
/// records"</i>. <b>That precondition has been met:</b> the Offboarding module ships, 64 files of it, and
/// <c>OffboardingCase</c> carries exactly the missing field.
/// </para>
///
/// <para>
/// <b>Why the proxy was wrong rather than imprecise, and why it was hard to notice.</b> <c>UpdatedAt</c> is
/// the row's last modification timestamp. Any later edit to a terminated employee's record — a name
/// correction, a document upload, a bulk touch by a migration — silently moved that employee's reported
/// termination date to the edit date. And <b>it failed in one direction only</b>: dates could only ever
/// drift <i>later</i>, so leavers migrated into recent periods and turnover looked more recent than it was.
/// A report that is wrong in one direction looks like a trend.
/// </para>
///
/// <para>
/// <see cref="ATerminatedEmployeesRecordBeingEditedLater_DoesNotMoveTheirTerminationDate"/> and
/// <see cref="APostTerminationEdit_DoesNotMoveAttritionIntoAnotherPeriod"/> are that defect asserted
/// directly: they edit the record after termination and check the reported date does not budge. Both fail
/// before this change.
/// </para>
/// </summary>
public sealed class EmployeeReportTerminationDateTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private static readonly DateOnly LeftOn = new(2026, 3, 20);
    private static readonly DateOnly QuarterStart = new(2026, 1, 1);
    private static readonly DateOnly QuarterEnd = new(2026, 3, 31);

    private readonly Organization _organization;
    private readonly Facility _facility;
    private readonly JobFamily _jobFamily;
    private readonly Job _job;
    private readonly OrgUnit _orgUnit;
    private readonly Position _position;

    public EmployeeReportTerminationDateTests()
    {
        _organization = Organization.Create("ORG1", "GreenLand Health");
        _facility = Facility.Create(_organization.Id, "FAC1", "Facility One", FacilityType.Hospital);
        _jobFamily = JobFamily.Create("JF1", "Nursing");
        _job = Job.Create("ICU-RN", "ICU Registered Nurse", _jobFamily.Id);
        _orgUnit = OrgUnit.Create(_facility.Id, "OU1", "ICU", OrgUnitType.Department);
        _position = Position.Create("POS1", _job.Id, _facility.Id, _orgUnit.Id, PositionEmploymentType.FullTime);

        // Filled, because turnover is terminations / CURRENT headcount and headcount comes from Filled
        // positions. With a Vacant one the denominator is zero, the rate is null, and every assertion below
        // would pass without measuring anything.
        _position.MarkFilled();

        _fixture.DbContext.AddRange(_organization, _facility, _jobFamily, _job, _orgUnit, _position);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetEmployeeReportQueryHandler ReportHandler() => new(_fixture.DbContext, _clock);

    /// <summary>
    /// A leaver, with or without the offboarding case that records when they actually went. The employee's
    /// own <c>EmploymentStatus</c> is what makes them a leaver in both cases — which is the point: the
    /// pre-Offboarding population is indistinguishable except by the absence of a case row.
    /// </summary>
    private async Task<Employee> LeaverAsync(
        string employeeNumber, DateOnly? lastWorkingDate, EmploymentStatus status = EmploymentStatus.Terminated)
    {
        var employee = Employee.Create(
            employeeNumber, PersonName.Create(employeeNumber, "Leaver"), Gender.Female,
            new DateOnly(1990, 1, 1), new DateOnly(2020, 1, 1), EmployeeType.FullTime, _position.Id, 1.0m);

        employee.ChangeStatus(status);
        _fixture.DbContext.Add(employee);

        if (lastWorkingDate is { } leftOn)
        {
            _fixture.DbContext.Add(OffboardingCase.Create(
                employee.Id, TerminationReason.Resignation, leftOn.AddDays(-30), leftOn, "HR"));
        }

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee;
    }

    /// <summary>
    /// Any later touch to the row. Recording a bank account is about as far from "when did this person
    /// leave" as an edit can get, which is exactly why it makes the point: nothing about the employment
    /// changed, and the audit column moved.
    ///
    /// <para>
    /// <b>It has to be a scalar on <c>Employee</c> itself, and that is a trap worth recording.</b> The first
    /// version of this helper corrected the employee's <i>name</i> — and <c>UpdatedAt</c> stayed <b>null</b>.
    /// <c>Name</c> is an owned <see cref="PersonName"/>, so changing it leaves the owner's own entry
    /// <c>Unchanged</c> and <c>AuditableEntitySaveChangesInterceptor</c>, which fires on
    /// <c>EntityState.Modified</c>, never sees it. A test written that way would have proved nothing while
    /// looking like it proved everything.
    /// </para>
    /// </summary>
    private async Task EditTheRecordLongAfterwardsAsync(Guid employeeId)
    {
        var employee = await _fixture.DbContext.Employees.SingleAsync(e => e.Id == employeeId);
        var before = employee.UpdatedAt;

        employee.UpdateBankingInfo("Arab Bank", "0001234567", "JO94ARAB0000000000001234567");

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // The setup has to actually move the column, or every test using it would pass for the wrong reason.
        var after = await _fixture.DbContext.Employees.AsNoTracking()
            .Where(e => e.Id == employeeId).Select(e => e.UpdatedAt).SingleAsync();

        Assert.NotNull(after);
        Assert.True(after != before, "the edit did not move UpdatedAt, so this test proves nothing");


    }

    private async Task<List<IReadOnlyDictionary<string, object>>> TerminationRowsAsync(
        DateOnly? periodStart = null, DateOnly? periodEnd = null)
    {
        var result = await ReportHandler().Handle(
            new GetEmployeeReportQuery(EmployeeReportType.Terminations, PeriodStart: periodStart, PeriodEnd: periodEnd),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        return result.Value.Rows.ToList();
    }

    // ---- (a) the dates come from the real field ------------------------------------------------------

    [Fact]
    public async Task ATerminationDate_ComesFromTheOffboardingCase()
    {
        await LeaverAsync("EMP1", LeftOn);

        var row = Assert.Single(await TerminationRowsAsync());

        Assert.Equal(LeftOn, row["terminatedAround"]);
    }

    [Fact]
    public async Task ThePeriodFilter_UsesTheOffboardingDateToo()
    {
        // The leaver went in March. Asking for January narrows them out, and asking for the quarter finds
        // them -- neither of which was reliable while the filter read a timestamp that drifts.
        await LeaverAsync("EMP1", LeftOn);

        Assert.Empty(await TerminationRowsAsync(QuarterStart, new DateOnly(2026, 1, 31)));
        Assert.Single(await TerminationRowsAsync(QuarterStart, QuarterEnd));
    }

    // ---- (b) the defect, asserted directly -----------------------------------------------------------

    [Fact]
    public async Task ATerminatedEmployeesRecordBeingEditedLater_DoesNotMoveTheirTerminationDate()
    {
        // THE DEFECT. Before this change the reported date became the edit date -- today -- and the leaver
        // moved out of the quarter they actually left in and into the current one.
        var employee = await LeaverAsync("EMP1", LeftOn);

        await EditTheRecordLongAfterwardsAsync(employee.Id);

        var row = Assert.Single(await TerminationRowsAsync());
        Assert.Equal(LeftOn, row["terminatedAround"]);

        // And the period filter agrees, which is the half a reader of the listing would never check.
        Assert.Single(await TerminationRowsAsync(QuarterStart, QuarterEnd));
    }

    // ---- (c) the pre-Offboarding population ---------------------------------------------------------

    [Fact]
    public async Task ALeaverWithNoOffboardingCase_IsStillListed_OnTheAuditColumn()
    {
        // The documented fallback, and the choice is deliberate: employees terminated before the Offboarding
        // module existed have no case row, and EXCLUDING them would change the NUMBER of terminations rather
        // than only their dates -- turnover would fall and the listing would lose its whole history, neither
        // of which looks like an error. An approximate date for a real leaver beats no leaver at all, and the
        // column is labelled "Terminated Around", which is honest about exactly this row.
        var legacy = await LeaverAsync("EMP-LEGACY", lastWorkingDate: null);
        await EditTheRecordLongAfterwardsAsync(legacy.Id);

        var row = Assert.Single(await TerminationRowsAsync());

        Assert.Equal("EMP-LEGACY", row["employeeNumber"]);
        Assert.Equal(DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime), row["terminatedAround"]);
    }

    [Fact]
    public async Task ALegacyLeaverNeverModifiedSinceCreation_IsExcluded_EXACTLYASBEFORE()
    {
        // An honest limitation, named rather than discovered later. The fallback is UpdatedAt, and UpdatedAt
        // is null until a row is modified at least once -- so a leaver with no offboarding case AND no edit
        // since creation has no termination-date signal at all and is left out.
        //
        // This is UNCHANGED behaviour: the previous filter read `&& x.UpdatedAt is not null` and excluded
        // exactly the same rows. Widening it to CreatedAt would add leavers this report has never shown,
        // which is a product decision about a historical population and not part of moving the signal.
        await LeaverAsync("EMP-PRISTINE", lastWorkingDate: null);

        Assert.Empty(await TerminationRowsAsync());
    }

    [Fact]
    public async Task ALeaverWithACase_AndOneWithout_AreBothListedWithTheirOwnDates()
    {
        // The two populations side by side, which is the state every real database is in.
        await LeaverAsync("EMP-CASE", LeftOn);
        var legacy = await LeaverAsync("EMP-LEGACY", lastWorkingDate: null);
        await EditTheRecordLongAfterwardsAsync(legacy.Id);

        var rows = await TerminationRowsAsync();

        Assert.Equal(2, rows.Count);
        Assert.Equal(LeftOn, Assert.Single(rows, r => (string)r["employeeNumber"] == "EMP-CASE")["terminatedAround"]);
        Assert.Equal(
            DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime),
            Assert.Single(rows, r => (string)r["employeeNumber"] == "EMP-LEGACY")["terminatedAround"]);
    }

    [Fact]
    public async Task WhenAnEmployeeHasMoreThanOneCase_TheNewestLastWorkingDateWins()
    {
        // A rehired employee who leaves again has two cases. The newest is the one that describes this
        // departure; taking the earliest would report a date from a previous employment.
        var employee = await LeaverAsync("EMP1", new DateOnly(2023, 5, 10));

        _fixture.DbContext.Add(OffboardingCase.Create(
            employee.Id, TerminationReason.Resignation, LeftOn.AddDays(-30), LeftOn, "HR"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var row = Assert.Single(await TerminationRowsAsync());

        Assert.Equal(LeftOn, row["terminatedAround"]);
    }

    [Fact]
    public async Task RetiredAndDeceasedAreLeaversToo_AndUseTheSameSignal()
    {
        // All three statuses are one real departure; the enum only records a more precise reason.
        await LeaverAsync("EMP-RET", LeftOn, EmploymentStatus.Retired);
        await LeaverAsync("EMP-DEC", LeftOn, EmploymentStatus.Deceased);
        await LeaverAsync("EMP-ACTIVE", LeftOn, EmploymentStatus.Active);

        var rows = await TerminationRowsAsync();

        // The active employee is not a leaver, even though a case row exists -- an offboarding case that has
        // been raised is not a departure until the employee's status says so.
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(LeftOn, r["terminatedAround"]));
    }

    // ---- (d) workforce-planning attrition ------------------------------------------------------------

    [Fact]
    public async Task APostTerminationEdit_DoesNotMoveAttritionIntoAnotherPeriod()
    {
        // The same defect on the planning side, and the one with the wider blast radius: turnover and
        // retention rates are derived from this count, so a drifting date silently restates both.
        var employee = await LeaverAsync("EMP1", LeftOn);

        var before = await TurnoverRateAsync(QuarterStart, QuarterEnd);
        Assert.NotNull(before);
        Assert.True(before > 0m, $"the leaver was not counted in their own period (rate {before})");

        await EditTheRecordLongAfterwardsAsync(employee.Id);

        Assert.Equal(before, await TurnoverRateAsync(QuarterStart, QuarterEnd));
    }

    [Fact]
    public async Task AttritionExcludesALeaverWhoWentInADifferentPeriod()
    {
        // The control: without it, a calculator that counted every leaver regardless of date would pass the
        // test above.
        await LeaverAsync("EMP1", new DateOnly(2025, 11, 4));

        Assert.Equal(0m, await TurnoverRateAsync(QuarterStart, QuarterEnd));
    }

    /// <summary>
    /// Attrition as the calculator actually reports it: a turnover RATE per org unit, terminations over
    /// current headcount. One filled position and one leaver in the period gives 100; a leaver outside the
    /// period gives 0. The rate is the number a planner reads, so it is the number worth asserting.
    /// </summary>
    private async Task<decimal?> TurnoverRateAsync(DateOnly periodStart, DateOnly periodEnd)
    {
        var summary = await WorkforcePlanningCalculator.ComputeAsync(
            _fixture.DbContext, _clock, periodStart, periodEnd, _facility.Id, null,
            retirementAge: 60, retirementRiskWindowYears: 5, CancellationToken.None);

        return Assert.Single(summary.Rows).TurnoverRatePercent;
    }

    public void Dispose() => _fixture.Dispose();
}
