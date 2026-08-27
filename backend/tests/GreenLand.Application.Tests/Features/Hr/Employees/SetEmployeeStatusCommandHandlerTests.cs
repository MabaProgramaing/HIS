using GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeStatus;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Employees;

/// <summary>
/// Spec §135: terminating an employee must also deactivate their linked login account. Deliberately
/// one-directional -- nothing anywhere re-activates the AppUser on a later re-activate/rehire, matching
/// this same handler's pre-existing "does not re-fill the position" precedent for <see cref="Position"/>.
/// </summary>
public sealed class SetEmployeeStatusCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private async Task<(Employee Employee, Position Position, AppUser AppUser)> SeedLinkedEmployeeAsync()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        var appUser = AppUser.Create("sara.youssef", "hash", PersonName.Create("Sara", "Youssef"), ContactInfo.Create("sara@example.com"));
        employee.LinkUserAccount(appUser.Id);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee, appUser);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return (employee, position, appUser);
    }

    [Fact]
    public async Task Handle_TerminatingLinkedEmployee_DeactivatesAppUser()
    {
        var (employee, _, appUser) = await SeedLinkedEmployeeAsync();
        var handler = new SetEmployeeStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetEmployeeStatusCommand(employee.Id, EmploymentStatus.Terminated), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reloaded = await _fixture.UnitOfWork.Repository<AppUser>().GetByIdAsync(appUser.Id, CancellationToken.None);
        Assert.False(reloaded!.IsActive);
    }

    [Fact]
    public async Task Handle_TerminatingLinkedEmployee_VacatesPosition()
    {
        var (employee, position, _) = await SeedLinkedEmployeeAsync();
        var handler = new SetEmployeeStatusCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new SetEmployeeStatusCommand(employee.Id, EmploymentStatus.Terminated), CancellationToken.None);

        var reloadedPosition = await _fixture.UnitOfWork.Repository<Position>().GetByIdAsync(position.Id, CancellationToken.None);
        Assert.Equal(PositionStatus.Vacant, reloadedPosition!.Status);
    }

    [Fact]
    public async Task Handle_SettingNonTerminatedStatus_DoesNotTouchAppUser()
    {
        var (employee, _, appUser) = await SeedLinkedEmployeeAsync();
        var handler = new SetEmployeeStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetEmployeeStatusCommand(employee.Id, EmploymentStatus.OnLeave), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reloaded = await _fixture.UnitOfWork.Repository<AppUser>().GetByIdAsync(appUser.Id, CancellationToken.None);
        Assert.True(reloaded!.IsActive);
    }

    [Fact]
    public async Task Handle_TerminatingUnlinkedEmployee_Succeeds()
    {
        var organization = Organization.Create("ORG2", "GreenLand Health 2");
        var facility = Facility.Create(organization.Id, "FAC2", "Second Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF2", "Admin");
        var orgUnit = OrgUnit.Create(facility.Id, "OU2", "Admin", OrgUnitType.Department);
        var job = Job.Create("ADM-01", "Administrator", jobFamily.Id);
        var position = Position.Create("POS2", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var employee = Employee.Create(
            "EMP2", PersonName.Create("No", "Account"), Gender.Male, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new SetEmployeeStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetEmployeeStatusCommand(employee.Id, EmploymentStatus.Terminated), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    public void Dispose() => _fixture.Dispose();
}
