using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class ContractTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var entity = Contract.Create("CT1", "SVC-2026-01");

        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var entity = Contract.Create("CT1", "SVC-2026-01");

        entity.Deactivate();
        Assert.False(entity.IsActive);

        entity.Reactivate();
        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => Contract.Create("CT1", " "));
    }
}
