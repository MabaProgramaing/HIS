using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class BranchTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var entity = Branch.Create("BR1", "Main Branch");

        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var entity = Branch.Create("BR1", "Main Branch");

        entity.Deactivate();
        Assert.False(entity.IsActive);

        entity.Reactivate();
        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => Branch.Create("BR1", " "));
    }
}
