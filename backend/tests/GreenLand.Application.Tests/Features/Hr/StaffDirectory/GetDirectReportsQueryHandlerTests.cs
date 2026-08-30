using GreenLand.Application.Features.Hr.StaffDirectory.Queries.GetDirectReports;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.StaffDirectory;

/// <summary>
/// P1 gap-analysis finding (spec §29): "Organizational chart based on effective-dated direct manager
/// relationships" and "Display acting/temporary manager status with date ranges." Both are answerable
/// directly from the existing EmploymentAssignment ledger -- confirmed via grep to have had zero test
/// coverage building an org-chart view on top of it before this file.
/// </summary>
public sealed class GetDirectReportsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _managerId;
    private readonly Guid _facilityId;
    private readonly Guid _orgUnitId;
    private readonly Guid _jobId;

    public GetDirectReportsQueryHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var managerPosition = Position.Create("POS-MGR", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        managerPosition.MarkFilled();

        var manager = Employee.Create(
            "MGR-EMP", PersonName.Create("Manager", "Person"), Gender.Female, new DateOnly(1980, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, managerPosition.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, managerPosition, manager);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _managerId = manager.Id;
        _facilityId = facility.Id;
        _orgUnitId = orgUnit.Id;
        _jobId = job.Id;
    }

    private GetDirectReportsQueryHandler CreateHandler() => new(_fixture.DbContext, new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 15, 0, 0, 0, TimeSpan.Zero)));

    private (Guid EmployeeId, Guid PositionId) SeedReport(string employeeNumber)
    {
        var position = Position.Create($"POS-{employeeNumber}", _jobId, _facilityId, _orgUnitId, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            employeeNumber, PersonName.Create("Report", employeeNumber), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m, currentManagerId: _managerId);

        _fixture.DbContext.AddRange(position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (employee.Id, position.Id);
    }

    private void OpenAssignment(Guid employeeId, Guid positionId, DateOnly effectiveFrom, DateOnly? effectiveTo, AssignmentChangeType? changeType = null)
    {
        var assignment = EmploymentAssignment.Open(employeeId, positionId, _managerId, 1.0m, effectiveFrom, null, changeType);

        if (effectiveTo is not null)
            assignment.Close(effectiveTo.Value);

        _fixture.DbContext.EmploymentAssignments.Add(assignment);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_CurrentOpenAssignment_ReturnsAsDirectReport()
    {
        var report = SeedReport("RPT-001");
        OpenAssignment(report.EmployeeId, report.PositionId, new DateOnly(2026, 1, 1), null);

        var result = await CreateHandler().Handle(new GetDirectReportsQuery(_managerId, null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        var entry = Assert.Single(result.Value);
        Assert.Equal("RPT-001", entry.EmployeeNumber);
        Assert.False(entry.IsActingOrTemporary);
    }

    [Fact]
    public async Task Handle_AssignmentClosedBeforeAsOfDate_IsExcluded()
    {
        var report = SeedReport("RPT-002");
        OpenAssignment(report.EmployeeId, report.PositionId, new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31));

        var result = await CreateHandler().Handle(new GetDirectReportsQuery(_managerId, null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task Handle_AsOfPastDate_ReturnsAssignmentActiveThatDay()
    {
        var report = SeedReport("RPT-003");
        OpenAssignment(report.EmployeeId, report.PositionId, new DateOnly(2025, 1, 1), new DateOnly(2025, 6, 30));

        var result = await CreateHandler().Handle(new GetDirectReportsQuery(_managerId, new DateOnly(2025, 3, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        Assert.Single(result.Value);
    }

    [Theory]
    [InlineData(AssignmentChangeType.ActingAssignment, true)]
    [InlineData(AssignmentChangeType.TemporaryAssignment, true)]
    [InlineData(AssignmentChangeType.Secondment, true)]
    [InlineData(AssignmentChangeType.Promotion, false)]
    public async Task Handle_ChangeType_DerivesIsActingOrTemporaryCorrectly(AssignmentChangeType changeType, bool expectedActingOrTemporary)
    {
        var report = SeedReport($"RPT-{changeType}");
        OpenAssignment(report.EmployeeId, report.PositionId, new DateOnly(2026, 1, 1), null, changeType);

        var result = await CreateHandler().Handle(new GetDirectReportsQuery(_managerId, null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        var entry = Assert.Single(result.Value);
        Assert.Equal(expectedActingOrTemporary, entry.IsActingOrTemporary);
    }

    public void Dispose() => _fixture.Dispose();
}
