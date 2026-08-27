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
    public void Create_TrimsArabicNameAndTreatsBlankAsNull()
    {
        Assert.Equal("سلسلة التبريد", ItemTag.Create("Cold Chain", " سلسلة التبريد ").ArabicName);
        Assert.Null(ItemTag.Create("Cold Chain", "   ").ArabicName);
        Assert.Null(ItemTag.Create("Cold Chain").ArabicName);
    }

    [Fact]
    public void Update_TrimsAndChangesName()
    {
        var tag = ItemTag.Create("Old Name");

        tag.Update(" New Name ", " اسم جديد ");

        Assert.Equal("New Name", tag.Name);
        Assert.Equal("اسم جديد", tag.ArabicName);
    }

    [Fact]
    public void Update_WithEmptyName_Throws()
    {
        var tag = ItemTag.Create("Name");

        Assert.Throws<ArgumentException>(() => tag.Update("", null));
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
