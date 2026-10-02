using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class BusinessUnitTests
{
    [Fact]
    public void Create_StartsActive()
    {
        var entity = BusinessUnit.Create("BU1", "Retail Segment");

        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var entity = BusinessUnit.Create("BU1", "Retail Segment");

        entity.Deactivate();
        Assert.False(entity.IsActive);

        entity.Reactivate();
        Assert.True(entity.IsActive);
    }

    [Fact]
    public void Create_WithoutName_Throws()
    {
        Assert.Throws<ArgumentException>(() => BusinessUnit.Create("BU1", " "));
    }
}
