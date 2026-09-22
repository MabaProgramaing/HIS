using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class ProjectTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var entity = Project.Create("PJ1", "Alpha Rollout");

        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var entity = Project.Create("PJ1", "Alpha Rollout");

        entity.Deactivate();
        Assert.False(entity.IsActive);

        entity.Reactivate();
        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => Project.Create("PJ1", " "));
    }
}
