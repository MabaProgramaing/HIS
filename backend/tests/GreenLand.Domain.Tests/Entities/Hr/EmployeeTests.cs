using GreenLand.Domain.Entities.Hr;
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

    private static Employee CreateValidEmployee() =>
        Employee.Create(
            "EMP-0001", PersonName.Create("Jane", "Doe"), Gender.Female, DateOfBirth, HireDate,
            EmployeeType.FullTime, Guid.NewGuid(), 1.0m);
}
