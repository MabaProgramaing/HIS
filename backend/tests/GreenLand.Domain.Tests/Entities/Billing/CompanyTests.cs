using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class CompanyTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var entity = Company.Create("CO1", "Head Office");

        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var entity = Company.Create("CO1", "Head Office");

        entity.Deactivate();
        Assert.False(entity.IsActive);

        entity.Reactivate();
        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => Company.Create("CO1", " "));
    }
}
