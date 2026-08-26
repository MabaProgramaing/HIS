using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class ItemTagTests
{
    [Fact]
    public void Create_TrimsNameAndSetsActive()
    {
        var tag = ItemTag.Create(" Cold Chain ");

        Assert.Equal("Cold Chain", tag.Name);
        Assert.True(tag.IsActive);
    }

    [Fact]
    public void Create_WithEmptyName_Throws()
    {
        Assert.Throws<ArgumentException>(() => ItemTag.Create(""));
        Assert.Throws<ArgumentException>(() => ItemTag.Create("   "));
    }

    [Fact]
    public void Update_TrimsAndChangesName()
    {
        var tag = ItemTag.Create("Old Name");

        tag.Update(" New Name ");

        Assert.Equal("New Name", tag.Name);
    }

    [Fact]
    public void Update_WithEmptyName_Throws()
    {
        var tag = ItemTag.Create("Name");

        Assert.Throws<ArgumentException>(() => tag.Update(""));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var tag = ItemTag.Create("Name");

        tag.Deactivate();

        Assert.False(tag.IsActive);
    }

    [Fact]
    public void Activate_SetsIsActiveTrue()
    {
        var tag = ItemTag.Create("Name");
        tag.Deactivate();

        tag.Activate();

        Assert.True(tag.IsActive);
    }
}
