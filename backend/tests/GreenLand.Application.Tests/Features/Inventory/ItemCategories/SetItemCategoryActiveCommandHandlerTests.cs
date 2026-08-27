using GreenLand.Application.Features.Inventory.ItemCategories.Commands.SetItemCategoryActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.ItemCategories;

public class SetItemCategoryActiveCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;

    public SetItemCategoryActiveCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_DeactivatingAnActiveCategory_SetsIsActiveFalse()
    {
        var handler = new SetItemCategoryActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetItemCategoryActiveCommand(_categoryId, false), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var category = await _fixture.DbContext.ItemCategories.FindAsync(_categoryId);
        Assert.False(category!.IsActive);
    }

    [Fact]
    public async Task Handle_ReactivatingADeactivatedCategory_SetsIsActiveTrue()
    {
        var handler = new SetItemCategoryActiveCommandHandler(_fixture.UnitOfWork);

        await handler.Handle(new SetItemCategoryActiveCommand(_categoryId, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await handler.Handle(new SetItemCategoryActiveCommand(_categoryId, true), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var category = await _fixture.DbContext.ItemCategories.FindAsync(_categoryId);
        Assert.True(category!.IsActive);
    }

    [Fact]
    public async Task Handle_WithNonExistentCategory_FailsNotFound()
    {
        var handler = new SetItemCategoryActiveCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new SetItemCategoryActiveCommand(Guid.NewGuid(), false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemCategory.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
