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

        item.Update("New Name", newCategoryId, newUomId, "اسم", "desc", true, true, 10m, "012345678905", 12m);

        Assert.Equal("A1", item.Code);
        Assert.Equal("New Name", item.Name);
        Assert.Equal(newCategoryId, item.CategoryId);
        Assert.Equal(newUomId, item.BaseUomId);
        Assert.Equal("اسم", item.ArabicName);
        Assert.True(item.LotTrackingRequired);
        Assert.True(item.ExpiryTrackingRequired);
        Assert.Equal(10m, item.MinQuantity);
        Assert.Equal("012345678905", item.Barcode);
        Assert.Equal(12m, item.UnitsPerCarton);
    }

    [Fact]
    public void Create_WithBarcode_TrimsAndPersistsIt()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid(), barcode: " 012345678905 ");

        Assert.Equal("012345678905", item.Barcode);
    }

    [Fact]
    public void Create_WithoutBarcode_LeavesItNull()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());

        Assert.Null(item.Barcode);
    }

    [Fact]
    public void Create_RejectsNegativeMinQuantity()
    {
        Assert.Throws<ArgumentException>(() =>
            Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid(), minQuantity: -1m));
    }

    [Fact]
    public void Update_RejectsNegativeMinQuantity()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());

        Assert.Throws<ArgumentException>(() =>
            item.Update("Name", item.CategoryId, item.BaseUomId, null, null, false, false, -1m, null, null));
    }

    [Fact]
    public void Create_RejectsNonPositiveUnitsPerCarton()
    {
        Assert.Throws<ArgumentException>(() =>
            Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid(), unitsPerCarton: 0m));

        Assert.Throws<ArgumentException>(() =>
            Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid(), unitsPerCarton: -5m));
    }

    [Fact]
    public void Create_WithoutUnitsPerCarton_LeavesItNull()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());

        Assert.Null(item.UnitsPerCarton);
    }

    [Fact]
    public void Update_RejectsNonPositiveUnitsPerCarton()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());

        Assert.Throws<ArgumentException>(() =>
            item.Update("Name", item.CategoryId, item.BaseUomId, null, null, false, false, null, null, 0m));
    }

    [Fact]
    public void AddTag_AttachesTagToItem()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());
        var tag = ItemTag.Create("Cold Chain");

        item.AddTag(tag);

        Assert.Single(item.Tags);
        Assert.Contains(item.Tags, t => t.Id == tag.Id);
    }

    [Fact]
    public void AddTag_AlreadyAttached_IsIdempotentNoOp()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());
        var tag = ItemTag.Create("Cold Chain");

        item.AddTag(tag);
        item.AddTag(tag);

        Assert.Single(item.Tags);
    }

    [Fact]
    public void RemoveTag_DetachesTagFromItem()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());
        var tag = ItemTag.Create("Cold Chain");
        item.AddTag(tag);

        item.RemoveTag(tag.Id);

        Assert.Empty(item.Tags);
    }

    [Fact]
    public void RemoveTag_NotAttached_IsNoOp()
    {
        var item = Item.Create("A1", "Name", Guid.NewGuid(), Guid.NewGuid());

        item.RemoveTag(Guid.NewGuid());

        Assert.Empty(item.Tags);
    }
}
