using GreenLand.Application.Features.Hr.LeaveBalances.Commands.SetOpeningLeaveBalance;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.LeaveBalances;

public sealed class SetOpeningLeaveBalanceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private (Employee Employee, LeaveType LeaveType) SeedEmployeeAndLeaveType()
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
        var leaveType = LeaveType.Create("ANNUAL", "Annual Leave", isPaid: true);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee, leaveType);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (employee, leaveType);
    }

    [Fact]
    public async Task Handle_ValidRequest_CreatesOpeningBalance()
    {
        var (employee, leaveType) = SeedEmployeeAndLeaveType();

        var handler = new SetOpeningLeaveBalanceCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(
            new SetOpeningLeaveBalanceCommand(employee.Id, leaveType.Id, 2026, 12m, new DateOnly(2026, 1, 1), null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var balance = Assert.Single(_fixture.DbContext.LeaveBalances);
        Assert.Equal(12m, balance.OpeningBalance);
    }

    [Fact]
    public async Task Handle_NonExistentEmployee_Fails()
    {
        var (_, leaveType) = SeedEmployeeAndLeaveType();

        var handler = new SetOpeningLeaveBalanceCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(
            new SetOpeningLeaveBalanceCommand(Guid.NewGuid(), leaveType.Id, 2026, 12m, new DateOnly(2026, 1, 1), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Employee.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentLeaveType_Fails()
    {
        var (employee, _) = SeedEmployeeAndLeaveType();

        var handler = new SetOpeningLeaveBalanceCommandHandler(_fixture.UnitOfWork);
        var result = await handler.Handle(
            new SetOpeningLeaveBalanceCommand(employee.Id, Guid.NewGuid(), 2026, 12m, new DateOnly(2026, 1, 1), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LeaveType.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_BalanceAlreadyExists_Fails()
    {
        var (employee, leaveType) = SeedEmployeeAndLeaveType();

        var handler = new SetOpeningLeaveBalanceCommandHandler(_fixture.UnitOfWork);
        var first = await handler.Handle(
            new SetOpeningLeaveBalanceCommand(employee.Id, leaveType.Id, 2026, 12m, new DateOnly(2026, 1, 1), null), CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await handler.Handle(
            new SetOpeningLeaveBalanceCommand(employee.Id, leaveType.Id, 2026, 5m, new DateOnly(2026, 1, 1), null), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("LeaveBalance.OpeningBalanceAlreadySet", second.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
