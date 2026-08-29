using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SalesTerritoryTests
{
    private static SalesTerritory CreateTerritory() => SalesTerritory.Create("NORTH", "Northern Region");

    [Fact]
    public void Create_ValidTerritory_SetsAllFieldsAndStartsActive()
    {
        var territory = SalesTerritory.Create("north", " Northern Region ");

        Assert.Equal("NORTH", territory.Code);
        Assert.Equal("Northern Region", territory.Name);
        Assert.True(territory.IsActive);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => SalesTerritory.Create("", "Northern Region"));

    [Fact]
    public void Create_EmptyName_Throws() =>
        Assert.Throws<ArgumentException>(() => SalesTerritory.Create("NORTH", ""));

    [Fact]
    public void Deactivate_ActiveTerritory_SetsIsActiveFalse()
    {
        var territory = CreateTerritory();

        territory.Deactivate();

        Assert.False(territory.IsActive);
    }

    [Fact]
    public void Reactivate_DeactivatedTerritory_SetsIsActiveTrue()
    {
        var territory = CreateTerritory();
        territory.Deactivate();

        territory.Reactivate();

        Assert.True(territory.IsActive);
    }
}
