using GreenLand.Application.Features.Inventory.Items.Queries.ListItems;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Items;

public class ListItemsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _coldChainTagId;
    private readonly Guid _highValueTagId;
    private readonly Guid _unusedTagId;

    public ListItemsQueryHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var coldChain = ItemTag.Create("Cold Chain");
        var highValue = ItemTag.Create("High Value");
        var unused = ItemTag.Create("Unused Tag");

        var itemA = Item.Create("ITEM-A", "Item A", category.Id, uom.Id);
        itemA.AddTag(coldChain);

        var itemB = Item.Create("ITEM-B", "Item B", category.Id, uom.Id);
        itemB.AddTag(highValue);

        var itemC = Item.Create("ITEM-C", "Item C", category.Id, uom.Id);
        // itemC has no tags

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.ItemTags.AddRange(coldChain, highValue, unused);
        _fixture.DbContext.Items.AddRange(itemA, itemB, itemC);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _coldChainTagId = coldChain.Id;
        _highValueTagId = highValue.Id;
        _unusedTagId = unused.Id;
    }

    private ListItemsQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_WithSingleTagFilter_ReturnsOnlyItemsWithThatTag()
    {
        var result = await CreateHandler().Handle(
            new ListItemsQuery(null, null, TagIds: [_coldChainTagId]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("ITEM-A", result.Value.Items[0].Code);
    }

    [Fact]
    public async Task Handle_WithMultipleTagFilter_ReturnsItemsWithAnyOfTheSelectedTags_OrSemantics()
    {
        var result = await CreateHandler().Handle(
            new ListItemsQuery(null, null, TagIds: [_coldChainTagId, _highValueTagId]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.Contains(result.Value.Items, i => i.Code == "ITEM-A");
        Assert.Contains(result.Value.Items, i => i.Code == "ITEM-B");
    }

    [Fact]
    public async Task Handle_WithTagNoItemHas_ReturnsEmptyResult()
    {
        var result = await CreateHandler().Handle(
            new ListItemsQuery(null, null, TagIds: [_unusedTagId]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task Handle_WithoutTagFilter_ReturnsAllItems()
    {
        var result = await CreateHandler().Handle(new ListItemsQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Items.Count);
    }

    [Fact]
    public async Task Handle_ItemDto_IncludesAttachedTags()
    {
        var result = await CreateHandler().Handle(new ListItemsQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var itemA = result.Value.Items.Single(i => i.Code == "ITEM-A");
        Assert.Single(itemA.Tags);
        Assert.Equal("Cold Chain", itemA.Tags[0].Name);

        var itemC = result.Value.Items.Single(i => i.Code == "ITEM-C");
        Assert.Empty(itemC.Tags);
    }

    public void Dispose() => _fixture.Dispose();
}
