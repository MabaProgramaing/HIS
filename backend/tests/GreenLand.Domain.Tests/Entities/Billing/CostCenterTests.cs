using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class CostCenterTests
{
    [Fact]
    public void Create_StartsActiveWithNoParent()
    {
        var costCenter = CostCenter.Create("CC-1000", "Data Center");

        Assert.True(costCenter.IsActive);
        Assert.Null(costCenter.ParentCostCenterId);
    }

    [Fact]
    public void Create_ChildCostCenter_StoresParent()
    {
        var parent = CostCenter.Create("CC-1000", "IT");
        var child = CostCenter.Create("CC-1010", "Data Center", parent.Id);

        Assert.Equal(parent.Id, child.ParentCostCenterId);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var costCenter = CostCenter.Create("CC-1000", "Data Center");

        costCenter.Deactivate();
        Assert.False(costCenter.IsActive);

        costCenter.Reactivate();
        Assert.True(costCenter.IsActive);
    }

    [Fact]
    public void Create_WithoutCode_Throws()
    {
        Assert.Throws<ArgumentException>(() => CostCenter.Create(" ", "Data Center"));
    }
}
