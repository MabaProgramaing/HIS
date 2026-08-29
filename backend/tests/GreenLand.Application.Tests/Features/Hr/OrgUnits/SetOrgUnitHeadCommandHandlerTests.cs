using GreenLand.Application.Features.Hr.OrgUnits.Commands.SetOrgUnitHead;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.OrgUnits;

/// <summary>
/// P1 gap-analysis finding: no OrgUnit head/acting-manager concept existed at all. First test coverage
/// this handler has ever had.
/// </summary>
public sealed class SetOrgUnitHeadCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _orgUnitId;
    private readonly Guid _employeeId;

    public SetOrgUnitHeadCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-HEAD1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "HEAD-EMP", PersonName.Create("Test", "Head"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _orgUnitId = orgUnit.Id;
        _employeeId = employee.Id;
    }

    private SetOrgUnitHeadCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidEmployee_SetsHead()
    {
        var result = await CreateHandler().Handle(new SetOrgUnitHeadCommand(_orgUnitId, _employeeId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.OrgUnits.Single(u => u.Id == _orgUnitId);
        Assert.Equal(_employeeId, reloaded.HeadEmployeeId);
    }

    [Fact]
    public async Task Handle_NullEmployeeId_ClearsHead()
    {
        await CreateHandler().Handle(new SetOrgUnitHeadCommand(_orgUnitId, _employeeId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new SetOrgUnitHeadCommand(_orgUnitId, null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.OrgUnits.Single(u => u.Id == _orgUnitId);
        Assert.Null(reloaded.HeadEmployeeId);
    }

    [Fact]
    public async Task Handle_NonExistentEmployee_Fails()
    {
        var result = await CreateHandler().Handle(new SetOrgUnitHeadCommand(_orgUnitId, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("OrgUnit.InvalidHeadEmployee", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentOrgUnit_Fails()
    {
        var result = await CreateHandler().Handle(new SetOrgUnitHeadCommand(Guid.NewGuid(), _employeeId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("OrgUnit.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
