using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class OrgUnitParentHistoryTests
{
    [Fact]
    public void Create_SetsFields()
    {
        var orgUnitId = Guid.NewGuid();
        var parentId = Guid.NewGuid();
        var effectiveFrom = new DateOnly(2026, 1, 1);

        var history = OrgUnitParentHistory.Create(orgUnitId, parentId, effectiveFrom);

        Assert.Equal(orgUnitId, history.OrgUnitId);
        Assert.Equal(parentId, history.ParentId);
        Assert.Equal(effectiveFrom, history.EffectiveFrom);
    }

    [Fact]
    public void Create_WithNullParentId_AllowsRoot()
    {
        var history = OrgUnitParentHistory.Create(Guid.NewGuid(), null, new DateOnly(2026, 1, 1));

        Assert.Null(history.ParentId);
    }

    [Fact]
    public void Create_WithEmptyOrgUnitId_Throws()
    {
        Assert.Throws<ArgumentException>(() => OrgUnitParentHistory.Create(Guid.Empty, Guid.NewGuid(), new DateOnly(2026, 1, 1)));
    }
}
