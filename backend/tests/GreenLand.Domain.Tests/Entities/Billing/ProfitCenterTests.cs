using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class ProfitCenterTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var profitCenter = ProfitCenter.Create("PC-100", "Retail Division");

        Assert.True(profitCenter.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var profitCenter = ProfitCenter.Create("PC-100", "Retail Division");

        profitCenter.Deactivate();
        Assert.False(profitCenter.IsActive);

        profitCenter.Reactivate();
        Assert.True(profitCenter.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => ProfitCenter.Create("PC-100", " "));
    }
}
