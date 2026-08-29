using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class OrgUnitTests
{
    [Fact]
    public void SetHead_WithValidEmployeeId_SetsHeadEmployeeId()
    {
        var orgUnit = CreateValidOrgUnit();
        var employeeId = Guid.NewGuid();

        orgUnit.SetHead(employeeId);

        Assert.Equal(employeeId, orgUnit.HeadEmployeeId);
    }

    [Fact]
    public void SetHead_WithEmptyGuid_Throws()
    {
        var orgUnit = CreateValidOrgUnit();

        Assert.Throws<ArgumentException>(() => orgUnit.SetHead(Guid.Empty));
    }

    [Fact]
    public void SetHead_ReplacesExistingHead()
    {
        var orgUnit = CreateValidOrgUnit();
        orgUnit.SetHead(Guid.NewGuid());
        var newHeadId = Guid.NewGuid();

        orgUnit.SetHead(newHeadId);

        Assert.Equal(newHeadId, orgUnit.HeadEmployeeId);
    }

    [Fact]
    public void ClearHead_WhenSet_SetsNull()
    {
        var orgUnit = CreateValidOrgUnit();
        orgUnit.SetHead(Guid.NewGuid());

        orgUnit.ClearHead();

        Assert.Null(orgUnit.HeadEmployeeId);
    }

    private static OrgUnit CreateValidOrgUnit() =>
        OrgUnit.Create(Guid.NewGuid(), "OU1", "ICU", OrgUnitType.Department);
}
