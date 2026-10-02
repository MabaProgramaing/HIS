using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class CustomDimensionTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var entity = CustomDimension.Create("CD1", "Slot A");

        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var entity = CustomDimension.Create("CD1", "Slot A");

        entity.Deactivate();
        Assert.False(entity.IsActive);

        entity.Reactivate();
        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => CustomDimension.Create("CD1", " "));
    }
}
