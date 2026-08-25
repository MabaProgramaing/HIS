using GreenLand.Application.Features.Inventory.ItemCategories.Commands.UpdateItemCategory;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.ItemCategories;

public class UpdateItemCategoryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;

    public UpdateItemCategoryCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Original Name", "الاسم الأصلي");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdateItemCategoryCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidCommand_UpdatesNameButNotCode()
    {
        var command = new UpdateItemCategoryCommand(_categoryId, "New Name", "اسم جديد");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var category = await _fixture.DbContext.ItemCategories.FindAsync(_categoryId);
        Assert.Equal("CAT1", category!.Code);
        Assert.Equal("New Name", category.Name);
        Assert.Equal("اسم جديد", category.ArabicName);
    }

    [Fact]
    public async Task Handle_NonExistentCategory_FailsNotFound()
    {
        var command = new UpdateItemCategoryCommand(Guid.NewGuid(), "Name", null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemCategory.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
