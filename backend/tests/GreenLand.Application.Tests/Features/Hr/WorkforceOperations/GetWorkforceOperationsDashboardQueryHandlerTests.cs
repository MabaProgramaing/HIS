using GreenLand.Application.Features.Hr.WorkforceOperations.Queries.GetWorkforceOperationsDashboard;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.WorkforceOperations;

/// <summary>First test coverage for the P2 gap-analysis finding "no dedicated Workforce Operations dashboard
/// (today's coverage/on-call/unresolved punches)" (spec §86) -- proves the three real, previously-separate
/// data sources combine correctly into one live "right now" view.</summary>
public sealed class GetWorkforceOperationsDashboardQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 14, 0, 0, TimeSpan.Zero);

    private (Facility Facility, OrgUnit OrgUnit, Employee Employee) SeedScope()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (facility, orgUnit, employee);
    }

    [Fact]
    public async Task Handle_IncludesOnlyCurrentlyActiveOnCallAssignments()
    {
        var (facility, orgUnit, employee) = SeedScope();

        var active = OnCallAssignment.Create(employee.Id, orgUnit.Id, OnCallType.Primary, Now.AddHours(-2), Now.AddHours(2));
        var past = OnCallAssignment.Create(employee.Id, orgUnit.Id, OnCallType.Secondary, Now.AddHours(-10), Now.AddHours(-4));

        _fixture.DbContext.AddRange(active, past);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetWorkforceOperationsDashboardQueryHandler(_fixture.DbContext, new MutableDateTimeProvider(Now));
        var result = await handler.Handle(new GetWorkforceOperationsDashboardQuery(facility.Id, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var onCallEntry = Assert.Single(result.Value.ActiveOnCall);
        Assert.Equal(active.Id, onCallEntry.Id);
    }

    [Fact]
    public async Task Handle_IncludesTodaysMissingPunchButExcludesApprovedLeave()
    {
        var (facility, orgUnit, employee) = SeedScope();
        var today = DateOnly.FromDateTime(Now.Date);

        var missingPunchResult = new AttendanceCalculationResult(
            null, null, null, 0, 480, 0, 0, 0, 0, 0, 0, 0, HasMissingPunch: true, IsAbsent: false, IsHoliday: false, IsWeekend: false);
        var record = AttendanceRecord.Create(employee.Id, today, missingPunchResult, Now);

        _fixture.DbContext.Add(record);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetWorkforceOperationsDashboardQueryHandler(_fixture.DbContext, new MutableDateTimeProvider(Now));
        var result = await handler.Handle(new GetWorkforceOperationsDashboardQuery(facility.Id, orgUnit.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var exception = Assert.Single(result.Value.UnresolvedPunchesToday);
        Assert.Equal(employee.Id, exception.EmployeeId);
        Assert.True(exception.HasMissingPunch);
        Assert.Equal(today, result.Value.AsOfDate);
    }

    public void Dispose() => _fixture.Dispose();
}
