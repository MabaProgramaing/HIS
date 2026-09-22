using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class AssetClassTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var assetClass = AssetClass.Create("LAPTOP", "Laptops", Guid.NewGuid());

        Assert.True(assetClass.IsActive);
    }

    [Fact]
    public void Create_WithoutCategory_Throws()
    {
        Assert.Throws<ArgumentException>(() => AssetClass.Create("LAPTOP", "Laptops", Guid.Empty));
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => AssetClass.Create("LAPTOP", " ", Guid.NewGuid()));
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var assetClass = AssetClass.Create("LAPTOP", "Laptops", Guid.NewGuid());

        assetClass.Deactivate();
        Assert.False(assetClass.IsActive);

        assetClass.Reactivate();
        Assert.True(assetClass.IsActive);
    }
}
