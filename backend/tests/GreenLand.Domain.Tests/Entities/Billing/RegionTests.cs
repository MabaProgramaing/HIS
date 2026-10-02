using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class RegionTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var entity = Region.Create("RG1", "North");

        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var entity = Region.Create("RG1", "North");

        entity.Deactivate();
        Assert.False(entity.IsActive);

        entity.Reactivate();
        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => Region.Create("RG1", " "));
    }
}
