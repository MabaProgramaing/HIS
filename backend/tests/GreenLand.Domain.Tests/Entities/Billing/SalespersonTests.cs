using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SalespersonTests
{
    private static Salesperson CreateSalesperson() => Salesperson.Create("SP1", "Jane Rep", "jane@example.com", 5m);

    [Fact]
    public void Create_ValidSalesperson_SetsFieldsAndStartsActive()
    {
        var salesperson = Salesperson.Create("sp1", " Jane Rep ", " jane@example.com ", 7.5m);

        Assert.Equal("SP1", salesperson.Code);
        Assert.Equal("Jane Rep", salesperson.Name);
        Assert.Equal("jane@example.com", salesperson.Email);
        Assert.Equal(7.5m, salesperson.CommissionPercentage);
        Assert.True(salesperson.IsActive);
    }

    [Fact]
    public void Create_WithoutEmail_LeavesItNull()
    {
        var salesperson = Salesperson.Create("SP1", "Jane Rep", null, 5m);

        Assert.Null(salesperson.Email);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => Salesperson.Create("", "Jane Rep", null, 5m));

    [Fact]
    public void Create_NegativeCommissionPercentage_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Salesperson.Create("SP1", "Jane Rep", null, -1m));

    [Fact]
    public void Create_CommissionPercentageOver100_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Salesperson.Create("SP1", "Jane Rep", null, 101m));

    [Fact]
    public void Create_CommissionPercentageExactly100_Succeeds()
    {
        var salesperson = Salesperson.Create("SP1", "Jane Rep", null, 100m);

        Assert.Equal(100m, salesperson.CommissionPercentage);
    }

    [Fact]
    public void Deactivate_ActiveSalesperson_SetsIsActiveFalse()
    {
        var salesperson = CreateSalesperson();

        salesperson.Deactivate();

        Assert.False(salesperson.IsActive);
    }

    [Fact]
    public void Reactivate_DeactivatedSalesperson_SetsIsActiveTrue()
    {
        var salesperson = CreateSalesperson();
        salesperson.Deactivate();

        salesperson.Reactivate();

        Assert.True(salesperson.IsActive);
    }

    [Fact]
    public void Create_LeavesSalesTerritoryIdNull()
    {
        var salesperson = CreateSalesperson();

        Assert.Null(salesperson.SalesTerritoryId);
    }

    [Fact]
    public void AssignTerritory_SetsSalesTerritoryId()
    {
        var salesperson = CreateSalesperson();
        var territoryId = Guid.NewGuid();

        salesperson.AssignTerritory(territoryId);

        Assert.Equal(territoryId, salesperson.SalesTerritoryId);
    }

    [Fact]
    public void AssignTerritory_Null_ClearsSalesTerritoryId()
    {
        var salesperson = CreateSalesperson();
        salesperson.AssignTerritory(Guid.NewGuid());

        salesperson.AssignTerritory(null);

        Assert.Null(salesperson.SalesTerritoryId);
    }

    [Fact]
    public void Create_LeavesSalesTeamIdNull()
    {
        var salesperson = CreateSalesperson();

        Assert.Null(salesperson.SalesTeamId);
    }

    [Fact]
    public void AssignTeam_SetsSalesTeamId()
    {
        var salesperson = CreateSalesperson();
        var teamId = Guid.NewGuid();

        salesperson.AssignTeam(teamId);

        Assert.Equal(teamId, salesperson.SalesTeamId);
    }

    [Fact]
    public void AssignTeam_Null_ClearsSalesTeamId()
    {
        var salesperson = CreateSalesperson();
        salesperson.AssignTeam(Guid.NewGuid());

        salesperson.AssignTeam(null);

        Assert.Null(salesperson.SalesTeamId);
    }
}
