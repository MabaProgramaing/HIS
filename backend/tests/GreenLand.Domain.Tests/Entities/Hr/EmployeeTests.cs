using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class EmployeeTests
{
    private static readonly DateOnly DateOfBirth = new(1990, 1, 1);
    private static readonly DateOnly HireDate = new(2020, 1, 1);

    [Fact]
    public void LinkUserAccount_WhenUnlinked_SetsUserId()
    {
        var employee = CreateValidEmployee();
        var userId = Guid.NewGuid();

        employee.LinkUserAccount(userId);

        Assert.Equal(userId, employee.UserId);
    }

    [Fact]
    public void LinkUserAccount_WithEmptyGuid_Throws()
    {
        var employee = CreateValidEmployee();

        Assert.Throws<ArgumentException>(() => employee.LinkUserAccount(Guid.Empty));
    }

    [Fact]
    public void LinkUserAccount_AlreadyLinkedToSameUser_DoesNotThrow()
    {
        var employee = CreateValidEmployee();
        var userId = Guid.NewGuid();
        employee.LinkUserAccount(userId);

        employee.LinkUserAccount(userId);

        Assert.Equal(userId, employee.UserId);
    }

    [Fact]
    public void LinkUserAccount_AlreadyLinkedToDifferentUser_Throws()
    {
        var employee = CreateValidEmployee();
        employee.LinkUserAccount(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => employee.LinkUserAccount(Guid.NewGuid()));
    }

    [Fact]
    public void UnlinkUserAccount_WhenLinked_ClearsUserId()
    {
        var employee = CreateValidEmployee();
        employee.LinkUserAccount(Guid.NewGuid());

        employee.UnlinkUserAccount();

        Assert.Null(employee.UserId);
    }

    [Fact]
    public void UnlinkUserAccount_WhenNotLinked_Throws()
    {
        var employee = CreateValidEmployee();

        Assert.Throws<InvalidOperationException>(() => employee.UnlinkUserAccount());
    }

    [Fact]
    public void Create_WithoutRehireOfEmployeeId_LeavesItNull()
    {
        var employee = CreateValidEmployee();

        Assert.Null(employee.RehireOfEmployeeId);
    }

    [Fact]
    public void Create_WithRehireOfEmployeeId_SetsLink()
    {
        var previousEmployeeId = Guid.NewGuid();

        var employee = Employee.Create(
            "EMP-0002", PersonName.Create("Jane", "Doe"), Gender.Female, DateOfBirth, HireDate,
            EmployeeType.FullTime, Guid.NewGuid(), 1.0m, rehireOfEmployeeId: previousEmployeeId);

        Assert.Equal(previousEmployeeId, employee.RehireOfEmployeeId);
    }

    [Fact]
    public void Create_RaisesEmployeeCreatedDomainEventExactlyOnce()
    {
        var positionId = Guid.NewGuid();

        var employee = Employee.Create(
            "EMP-0003", PersonName.Create("Jane", "Doe"), Gender.Female, DateOfBirth, HireDate,
            EmployeeType.FullTime, positionId, 1.0m);

        var domainEvent = Assert.Single(employee.DomainEvents);
        var created = Assert.IsType<EmployeeCreatedDomainEvent>(domainEvent);
        Assert.Equal(employee.Id, created.EmployeeId);
        Assert.Equal(positionId, created.PositionId);
    }

    [Fact]
    public void Activate_WhenInactive_SetsIsActiveAndRaisesEvent()
    {
        var employee = CreateValidEmployee();
        employee.Deactivate();
        employee.ClearDomainEvents();

        employee.Activate();

        Assert.True(employee.IsActive);
        var domainEvent = Assert.Single(employee.DomainEvents);
        Assert.IsType<EmployeeActivatedDomainEvent>(domainEvent);
    }

    [Fact]
    public void Activate_WhenAlreadyActive_DoesNotRaiseEvent()
    {
        var employee = CreateValidEmployee();
        employee.ClearDomainEvents();

        employee.Activate();

        Assert.True(employee.IsActive);
        Assert.Empty(employee.DomainEvents);
    }

    [Fact]
    public void AssignTo_WhenPositionChanges_RaisesEmployeePositionChangedDomainEvent()
    {
        var employee = CreateValidEmployee();
        var oldPositionId = employee.CurrentPositionId;
        var newPositionId = Guid.NewGuid();
        employee.ClearDomainEvents();

        employee.AssignTo(newPositionId, null, 1.0m);

        var domainEvent = Assert.Single(employee.DomainEvents);
        var changed = Assert.IsType<EmployeePositionChangedDomainEvent>(domainEvent);
        Assert.Equal(oldPositionId, changed.OldPositionId);
        Assert.Equal(newPositionId, changed.NewPositionId);
    }

    [Fact]
    public void AssignTo_WhenPositionUnchanged_DoesNotRaiseEvent()
    {
        var employee = CreateValidEmployee();
        var samePositionId = employee.CurrentPositionId;
        employee.ClearDomainEvents();

        employee.AssignTo(samePositionId, null, 1.0m);

        Assert.Empty(employee.DomainEvents);
    }

    [Fact]
    public void Transfer_AlwaysRaisesEmployeeTransferredDomainEvent_EvenAlongsidePositionChanged()
    {
        var employee = CreateValidEmployee();
        var newPositionId = Guid.NewGuid();
        var newManagerId = Guid.NewGuid();
        employee.ClearDomainEvents();

        employee.Transfer(newPositionId, newManagerId, 1.0m);

        Assert.Equal(2, employee.DomainEvents.Count);
        Assert.Contains(employee.DomainEvents, e => e is EmployeePositionChangedDomainEvent);
        var transferred = Assert.Single(employee.DomainEvents.OfType<EmployeeTransferredDomainEvent>());
        Assert.Equal(newPositionId, transferred.NewPositionId);
        Assert.Equal(newManagerId, transferred.NewManagerId);
    }

    [Fact]
    public void Transfer_WithSamePositionDifferentManager_StillRaisesTransferredButNotPositionChanged()
    {
        var employee = CreateValidEmployee();
        var samePositionId = employee.CurrentPositionId;
        var newManagerId = Guid.NewGuid();
        employee.ClearDomainEvents();

        employee.Transfer(samePositionId, newManagerId, 1.0m);

        var domainEvent = Assert.Single(employee.DomainEvents);
        Assert.IsType<EmployeeTransferredDomainEvent>(domainEvent);
    }

    [Fact]
    public void ChangeStatus_ToTerminated_RaisesEmployeeTerminatedDomainEvent()
    {
        var employee = CreateValidEmployee();
        employee.ClearDomainEvents();

        employee.ChangeStatus(EmploymentStatus.Terminated);

        var domainEvent = Assert.Single(employee.DomainEvents);
        var terminated = Assert.IsType<EmployeeTerminatedDomainEvent>(domainEvent);
        Assert.Equal(EmploymentStatus.Active, terminated.PreviousStatus);
    }

    [Fact]
    public void ChangeStatus_AlreadyTerminated_DoesNotRaiseEventAgain()
    {
        var employee = CreateValidEmployee();
        employee.ChangeStatus(EmploymentStatus.Terminated);
        employee.ClearDomainEvents();

        employee.ChangeStatus(EmploymentStatus.Terminated);

        Assert.Empty(employee.DomainEvents);
    }

    [Fact]
    public void ChangeStatus_ToNonTerminatedStatus_DoesNotRaiseEvent()
    {
        var employee = CreateValidEmployee();
        employee.ClearDomainEvents();

        employee.ChangeStatus(EmploymentStatus.OnLeave);

        Assert.Empty(employee.DomainEvents);
    }

    private static Employee CreateValidEmployee() =>
        Employee.Create(
            "EMP-0001", PersonName.Create("Jane", "Doe"), Gender.Female, DateOfBirth, HireDate,
            EmployeeType.FullTime, Guid.NewGuid(), 1.0m);
}
