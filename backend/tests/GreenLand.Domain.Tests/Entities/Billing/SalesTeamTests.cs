using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SalesTeamTests
{
    private static SalesTeam CreateTeam() => SalesTeam.Create("ALPHA", "Alpha Team");

    [Fact]
    public void Create_ValidTeam_SetsAllFieldsAndStartsActive()
    {
        var team = SalesTeam.Create("alpha", " Alpha Team ");

        Assert.Equal("ALPHA", team.Code);
        Assert.Equal("Alpha Team", team.Name);
        Assert.True(team.IsActive);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => SalesTeam.Create("", "Alpha Team"));

    [Fact]
    public void Create_EmptyName_Throws() =>
        Assert.Throws<ArgumentException>(() => SalesTeam.Create("ALPHA", ""));

    [Fact]
    public void Deactivate_ActiveTeam_SetsIsActiveFalse()
    {
        var team = CreateTeam();

        team.Deactivate();

        Assert.False(team.IsActive);
    }

    [Fact]
    public void Reactivate_DeactivatedTeam_SetsIsActiveTrue()
    {
        var team = CreateTeam();
        team.Deactivate();

        team.Reactivate();

        Assert.True(team.IsActive);
    }
}
