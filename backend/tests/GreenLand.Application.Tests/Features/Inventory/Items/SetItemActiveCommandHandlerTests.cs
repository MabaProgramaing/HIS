using GreenLand.Application.Features.Inventory.Items.Commands.SetItemActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Items;

public class SetItemActiveCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _itemId;

    public SetItemActiveCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _itemId = item.Id;

        // A fresh request scope starts with an empty tracker; clearing keeps these tests representative
        // of one. (GetByIdAsync used to return a detached copy that Update() then collided with -- fixed
        // in the repository, see GenericRepositoryTests -- so this is hygiene now, not a workaround.)
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_DeactivatingAnActiveItem_SetsIsActiveFalse()
    {
        var handler = new SetItemActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetItemActiveCommand(_itemId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var item = await _fixture.DbContext.Items.FindAsync(_itemId);
        Assert.False(item!.IsActive);
    }

    [Fact]
    public async Task Handle_ReactivatingADeactivatedItem_SetsIsActiveTrue()
    {
        var handler = new SetItemActiveCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new SetItemActiveCommand(_itemId, false), CancellationToken.None);

        // Mirrors a fresh request scope: production code gets a new DbContext per HTTP request, so
        // the tracked entity from the first Handle() call would not still be attached for the second.
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new SetItemActiveCommand(_itemId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var item = await _fixture.DbContext.Items.FindAsync(_itemId);
        Assert.True(item!.IsActive);
    }

    [Fact]
    public async Task Handle_WithNonExistentItem_FailsNotFound()
    {
        var handler = new SetItemActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetItemActiveCommand(Guid.NewGuid(), false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
