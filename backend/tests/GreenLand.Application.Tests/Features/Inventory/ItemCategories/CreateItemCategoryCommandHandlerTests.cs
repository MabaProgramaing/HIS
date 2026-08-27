using GreenLand.Application.Features.Inventory.ItemCategories.Commands.CreateItemCategory;
using GreenLand.Application.Tests.TestDoubles;

namespace GreenLand.Application.Tests.Features.Inventory.ItemCategories;

public class CreateItemCategoryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateItemCategoryCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesItemCategory()
    {
        var command = new CreateItemCategoryCommand("CAT1", "Category One", "الفئة الأولى");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var category = await _fixture.DbContext.ItemCategories.FindAsync(result.Value);
        Assert.NotNull(category);
        Assert.Equal("CAT1", category!.Code);
        Assert.Equal("Category One", category.Name);
        Assert.Equal("الفئة الأولى", category.ArabicName);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsConflict()
    {
        await CreateHandler().Handle(new CreateItemCategoryCommand("DUP1", "First", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateItemCategoryCommand("DUP1", "Second", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemCategory.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCodeDifferentCasing_FailsConflict()
    {
        await CreateHandler().Handle(new CreateItemCategoryCommand("dup2", "First", null), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CreateItemCategoryCommand("DUP2", "Second", null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ItemCategory.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
