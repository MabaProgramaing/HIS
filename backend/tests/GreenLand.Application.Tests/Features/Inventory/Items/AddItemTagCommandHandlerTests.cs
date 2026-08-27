using GreenLand.Application.Features.Inventory.Items.Commands.AddItemTag;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Items;

public class AddItemTagCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;
    private readonly Guid _tagId;

    public AddItemTagCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var tag = ItemTag.Create("Cold Chain");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.ItemTags.Add(tag);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemId = item.Id;
        _tagId = tag.Id;
    }

    private AddItemTagCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidCommand_AttachesTagToItem()
    {
        var result = await CreateHandler().Handle(new AddItemTagCommand(_itemId, _tagId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var item = await _fixture.DbContext.Items.Include(i => i.Tags).SingleAsync(i => i.Id == _itemId);
        Assert.Single(item.Tags);
        Assert.Contains(item.Tags, t => t.Id == _tagId);
    }

    [Fact]
    public async Task Handle_AttachingSameTagTwice_IsIdempotentAndDoesNotDuplicateTheJoinRow()
    {
        var first = await CreateHandler().Handle(new AddItemTagCommand(_itemId, _tagId), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CreateHandler().Handle(new AddItemTagCommand(_itemId, _tagId), CancellationToken.None);
        Assert.True(second.IsSuccess);

        var item = await _fixture.DbContext.Items.Include(i => i.Tags).SingleAsync(i => i.Id == _itemId);
        Assert.Single(item.Tags);
    }

    [Fact]
    public async Task Handle_NonExistentItem_FailsNotFound()
    {
        var result = await CreateHandler().Handle(new AddItemTagCommand(Guid.NewGuid(), _tagId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentTag_FailsNotFound()
    {
        var result = await CreateHandler().Handle(new AddItemTagCommand(_itemId, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemTag.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
