using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class AssetCategoryTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var category = AssetCategory.Create("IT", "IT Equipment");

        Assert.True(category.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var category = AssetCategory.Create("IT", "IT Equipment");

        category.Deactivate();
        Assert.False(category.IsActive);

        category.Reactivate();
        Assert.True(category.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => AssetCategory.Create("IT", " "));
    }
}
