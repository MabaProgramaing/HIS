using GreenLand.Application.Features.Hr.Offboarding.Commands.CreateOffboardingCase;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Offboarding;

/// <summary>
/// P1 gap-analysis finding: opening an offboarding case previously had no effect at all on the
/// employee's own <see cref="EmploymentStatus"/>. Confirmed via grep to have had zero test coverage
/// for this handler before this file.
/// </summary>
public sealed class CreateOffboardingCaseCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateOffboardingCaseCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private Employee SeedEmployee()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-OFF1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "OFF-EMP", PersonName.Create("Test", "Offboarding"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee;
    }

    [Fact]
    public async Task Handle_ActiveEmployee_MovesEmployeeToNoticePeriod()
    {
        var employee = SeedEmployee();

        var command = new CreateOffboardingCaseCommand(
            employee.Id, TerminationReason.Resignation, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), "Manager");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.Employees.Single(e => e.Id == employee.Id);
        Assert.Equal(EmploymentStatus.NoticePeriod, reloaded.EmploymentStatus);
    }

    [Fact]
    public async Task Handle_OnLeaveEmployee_KeepsOnLeaveStatus()
    {
        var employee = SeedEmployee();
        employee.ChangeStatus(EmploymentStatus.OnLeave);
        _fixture.DbContext.Employees.Update(employee);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateOffboardingCaseCommand(
            employee.Id, TerminationReason.Resignation, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), "Manager");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var reloaded = _fixture.DbContext.Employees.Single(e => e.Id == employee.Id);
        Assert.Equal(EmploymentStatus.OnLeave, reloaded.EmploymentStatus);
    }

    [Fact]
    public async Task Handle_AlreadyTerminatedEmployee_Fails()
    {
        var employee = SeedEmployee();
        employee.ChangeStatus(EmploymentStatus.Terminated);
        _fixture.DbContext.Employees.Update(employee);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateOffboardingCaseCommand(
            employee.Id, TerminationReason.Resignation, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31), "Manager");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Employee.AlreadyTerminated", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
