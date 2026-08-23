using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class ItemTests
{
    [Fact]
    public void Create_NormalizesCodeToUppercaseAndTrimsInputs()
    {
        var item = Item.Create(" abc-1 ", " Gauze Pad ", Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal("ABC-1", item.Code);
        Assert.Equal("Gauze Pad", item.Name);
        Assert.True(item.IsActive);
    }

    [Fact]
    public void Create_WithEmptyCategoryId_Throws()
    {
        Assert.Throws<ArgumentException>(() => Item.Create("A1", "Name", Guid.Empty, Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithEmptyBaseUomId_Throws()
    {
        Assert.Throws<ArgumentException>(() => Item.Create("A1", "Name", Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());

        item.Deactivate();

        Assert.False(item.IsActive);
    }

    [Fact]
    public void Update_ChangesMutableFieldsButNotCode()
    {
        var item = Item.Create("A1", "Old Name", Guid.NewGuid(), Guid.NewGuid());
        var newCategoryId = Guid.NewGuid();
        var newUomId = Guid.NewGuid();

        item.Update("New Name", newCategoryId, newUomId, "اسم", "desc", true, true);

        Assert.Equal("A1", item.Code);
        Assert.Equal("New Name", item.Name);
        Assert.Equal(newCategoryId, item.CategoryId);
        Assert.Equal(newUomId, item.BaseUomId);
        Assert.Equal("اسم", item.ArabicName);
        Assert.True(item.LotTrackingRequired);
        Assert.True(item.ExpiryTrackingRequired);
    }
}
