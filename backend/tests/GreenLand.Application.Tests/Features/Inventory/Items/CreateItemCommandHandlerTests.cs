using GreenLand.Application.Features.Inventory.Items.Commands.CreateItem;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Items;

public class CreateItemCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;

    public CreateItemCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
    }

    private CreateItemCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private CreateItemCommand ValidCommand(string code = "ITEM1", string? barcode = null) =>
        new(code, "Item One", _categoryId, _uomId, null, null, false, false, null, barcode);

    [Fact]
    public async Task Handle_ValidCommand_CreatesItem()
    {
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var item = await _fixture.DbContext.Items.FindAsync(result.Value);
        Assert.NotNull(item);
        Assert.Equal("ITEM1", item!.Code);
        Assert.True(item.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsConflict()
    {
        await CreateHandler().Handle(ValidCommand("DUP1"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(ValidCommand("DUP1"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCodeDifferentCasing_FailsConflict()
    {
        await CreateHandler().Handle(ValidCommand("dup2"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(ValidCommand("DUP2"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentCategory_FailsValidation()
    {
        var command = new CreateItemCommand("ITEM2", "Item Two", Guid.NewGuid(), _uomId, null, null, false, false, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.InvalidCategory", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentUom_FailsValidation()
    {
        var command = new CreateItemCommand("ITEM3", "Item Three", _categoryId, Guid.NewGuid(), null, null, false, false, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.InvalidUom", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithMinQuantity_PersistsThreshold()
    {
        var command = new CreateItemCommand("ITEM4", "Item Four", _categoryId, _uomId, null, null, false, false, 15m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = await _fixture.DbContext.Items.FindAsync(result.Value);
        Assert.Equal(15m, item!.MinQuantity);
    }

    [Fact]
    public async Task Handle_WithBarcode_PersistsIt()
    {
        var result = await CreateHandler().Handle(ValidCommand("ITEM5", "012345678905"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = await _fixture.DbContext.Items.FindAsync(result.Value);
        Assert.Equal("012345678905", item!.Barcode);
    }

    [Fact]
    public async Task Handle_DuplicateBarcode_FailsConflict()
    {
        await CreateHandler().Handle(ValidCommand("ITEM6", "999999999999"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(ValidCommand("ITEM7", "999999999999"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.BarcodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_MultipleItemsWithNoBarcode_DoNotConflict()
    {
        await CreateHandler().Handle(ValidCommand("ITEM8"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(ValidCommand("ITEM9"), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_WithUnitsPerCarton_PersistsIt()
    {
        var command = new CreateItemCommand("ITEM10", "Item Ten", _categoryId, _uomId, null, null, false, false, null, null, 24m);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = await _fixture.DbContext.Items.FindAsync(result.Value);
        Assert.Equal(24m, item!.UnitsPerCarton);
    }

    [Fact]
    public async Task Handle_WithoutUnitsPerCarton_LeavesItNull()
    {
        var result = await CreateHandler().Handle(ValidCommand("ITEM11"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = await _fixture.DbContext.Items.FindAsync(result.Value);
        Assert.Null(item!.UnitsPerCarton);
    }

    [Fact]
    public async Task Handle_NonPositiveUnitsPerCarton_ThrowsFromDomain()
    {
        var command = new CreateItemCommand("ITEM12", "Item Twelve", _categoryId, _uomId, null, null, false, false, null, null, 0m);

        await Assert.ThrowsAsync<ArgumentException>(() => CreateHandler().Handle(command, CancellationToken.None));
    }

    public void Dispose() => _fixture.Dispose();
}
