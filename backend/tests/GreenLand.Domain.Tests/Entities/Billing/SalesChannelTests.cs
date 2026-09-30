using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SalesChannelTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var entity = SalesChannel.Create("SC1", "Online");

        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var entity = SalesChannel.Create("SC1", "Online");

        entity.Deactivate();
        Assert.False(entity.IsActive);

        entity.Reactivate();
        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => SalesChannel.Create("SC1", " "));
    }
}
