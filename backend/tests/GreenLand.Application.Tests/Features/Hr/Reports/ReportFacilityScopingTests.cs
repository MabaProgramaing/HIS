using GreenLand.Application.Features.Hr.Reports;
using GreenLand.Application.Features.Hr.Reports.Queries.GetEmployeeReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetPayrollReport;
using GreenLand.Application.Features.Hr.Reports.Queries.GetRosterReport;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Reports;

/// <summary>
/// Spec §31 row-level report scoping, end to end against three genuinely different shapes:
/// <see cref="GetEmployeeReportQueryHandler"/> (a plain <c>FacilityId</c> filter, the shape
/// <see cref="FacilityScopeBehaviorTests"/> already proves the pipeline behavior overrides correctly),
/// <see cref="GetPayrollReportQueryHandler"/> (scoped to one <see cref="PayrollRun"/>'s own facility, a
/// direct Forbidden check rather than a filterable parameter), and <see cref="GetRosterReportQueryHandler"/>
/// (scoped by <c>OrgUnitId</c>, resolved through <c>OrgUnit.FacilityId</c> rather than a facility column of
/// its own). First-ever coverage for all three handlers.
/// </summary>
public sealed class ReportFacilityScopingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Organization _organization;
    private readonly Facility _facilityA;
    private readonly Facility _facilityB;
    private readonly JobFamily _jobFamily;
    private readonly Job _job;
    private readonly OrgUnit _orgUnitA;
    private readonly OrgUnit _orgUnitB;

    public ReportFacilityScopingTests()
    {
        _organization = Organization.Create("ORG1", "GreenLand Health");
        _facilityA = Facility.Create(_organization.Id, "FACA", "Facility A", FacilityType.Hospital);
        _facilityB = Facility.Create(_organization.Id, "FACB", "Facility B", FacilityType.Hospital);
        _jobFamily = JobFamily.Create("JF1", "Nursing");
        _job = Job.Create("ICU-RN", "ICU Registered Nurse", _jobFamily.Id);
        _orgUnitA = OrgUnit.Create(_facilityA.Id, "OUA", "ICU A", OrgUnitType.Department);
        _orgUnitB = OrgUnit.Create(_facilityB.Id, "OUB", "ICU B", OrgUnitType.Department);

        _fixture.DbContext.AddRange(_organization, _facilityA, _facilityB, _jobFamily, _job, _orgUnitA, _orgUnitB);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task EmployeeReport_RestrictedCaller_OnlySeesTheirOwnFacilitysEmployees_RegardlessOfWhatTheyAsked()
    {
        var positionA = Position.Create("POSA", _job.Id, _facilityA.Id, _orgUnitA.Id, PositionEmploymentType.FullTime);
        var positionB = Position.Create("POSB", _job.Id, _facilityB.Id, _orgUnitB.Id, PositionEmploymentType.FullTime);
        var employeeA = Employee.Create(
            "EMPA", PersonName.Create("A", "Employee"), Gender.Female, new DateOnly(1990, 1, 1), new DateOnly(2020, 1, 1),
            EmployeeType.FullTime, positionA.Id, 1.0m);
        var employeeB = Employee.Create(
            "EMPB", PersonName.Create("B", "Employee"), Gender.Female, new DateOnly(1990, 1, 1), new DateOnly(2020, 1, 1),
            EmployeeType.FullTime, positionB.Id, 1.0m);

        _fixture.DbContext.AddRange(positionA, positionB, employeeA, employeeB);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        // Simulates FacilityScopeBehavior already having overridden FacilityId to the caller's own facility
        // (Facility A) before the handler ran -- even though the request itself asks for Facility B.
        var request = new GetEmployeeReportQuery(EmployeeReportType.Master, FacilityId: _facilityB.Id) { FacilityId = _facilityA.Id };
        var handler = new GetEmployeeReportQueryHandler(_fixture.DbContext, new FakeDateTimeProvider());

        var result = await handler.Handle(request, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("EMPA", row["employeeNumber"]);
    }

    [Fact]
    public async Task PayrollReport_RestrictedCaller_ForbiddenWhenRunBelongsToADifferentFacility()
    {
        var run = PayrollRun.Create("PR1", _facilityB.Id, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        _fixture.DbContext.Add(run);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPayrollReportQueryHandler(
            _fixture.DbContext, new FakeCurrentUserService(), new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = _facilityA.Id });

        var result = await handler.Handle(new GetPayrollReportQuery(PayrollReportType.PayrollSummary, run.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Reports.FacilityRestricted", result.FirstError.Code);
    }

    [Fact]
    public async Task PayrollReport_RestrictedCaller_SucceedsWhenRunBelongsToTheirOwnFacility()
    {
        var run = PayrollRun.Create("PR1", _facilityA.Id, PayrollRunType.Regular, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), null);
        _fixture.DbContext.Add(run);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPayrollReportQueryHandler(
            _fixture.DbContext, new FakeCurrentUserService(), new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = _facilityA.Id });

        var result = await handler.Handle(new GetPayrollReportQuery(PayrollReportType.PayrollSummary, run.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    [Fact]
    public async Task RosterReport_RestrictedCaller_OnlySeesRequirementsForOrgUnitsInTheirOwnFacility()
    {
        var shift = Shift.Create(
            _facilityA.Id, "DAY", "Day Shift", ShiftType.EightHour, new TimeOnly(7, 0), new TimeOnly(19, 0),
            crossesMidnight: false, breakMinutes: 30, gracePeriodMinutes: 10, minimumHours: 8m, maximumHours: 12m,
            nightWindowStart: null, nightWindowEnd: null);
        var requirementA = RosterRequirement.Create(_orgUnitA.Id, shift.Id, _job.Id, null, minimumCount: 2, null);
        var requirementB = RosterRequirement.Create(_orgUnitB.Id, shift.Id, _job.Id, null, minimumCount: 3, null);

        _fixture.DbContext.AddRange(shift, requirementA, requirementB);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetRosterReportQueryHandler(
            _fixture.DbContext, new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = _facilityA.Id });

        var result = await handler.Handle(
            new GetRosterReportQuery(RosterReportType.StaffCoverage, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 7)),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("ICU A", row["orgUnit"]);
    }

    [Fact]
    public async Task RosterReport_RestrictedCaller_ForbiddenWhenExplicitlyRequestingAnOutOfScopeOrgUnit()
    {
        var handler = new GetRosterReportQueryHandler(
            _fixture.DbContext, new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = _facilityA.Id });

        var result = await handler.Handle(
            new GetRosterReportQuery(RosterReportType.StaffCoverage, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 7), OrgUnitId: _orgUnitB.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Reports.FacilityRestricted", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
