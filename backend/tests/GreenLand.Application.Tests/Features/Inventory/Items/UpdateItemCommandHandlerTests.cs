using GreenLand.Application.Features.Inventory.Items.Commands.UpdateItem;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Items;

public class UpdateItemCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _categoryId;
    private readonly Guid _uomId;
    private readonly Guid _itemId;

    public UpdateItemCommandHandlerTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Original Name", category.Id, uom.Id);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        _categoryId = category.Id;
        _uomId = uom.Id;
        _itemId = item.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UpdateItemCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_UpdatesMutableFieldsButNotCode()
    {
        var command = new UpdateItemCommand(_itemId, "New Name", _categoryId, _uomId, "اسم", "desc", true, true, 5m, "012345678905");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var item = await _fixture.DbContext.Items.FindAsync(_itemId);
        Assert.Equal("ITEM1", item!.Code);
        Assert.Equal("New Name", item.Name);
        Assert.Equal("اسم", item.ArabicName);
        Assert.True(item.LotTrackingRequired);
        Assert.Equal(5m, item.MinQuantity);
        Assert.Equal("012345678905", item.Barcode);
    }

    [Fact]
    public async Task Handle_NonExistentItem_FailsNotFound()
    {
        var command = new UpdateItemCommand(Guid.NewGuid(), "Name", _categoryId, _uomId, null, null, false, false, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentCategory_FailsValidation()
    {
        var command = new UpdateItemCommand(_itemId, "New Name", Guid.NewGuid(), _uomId, null, null, false, false, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.InvalidCategory", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentUom_FailsValidation()
    {
        var command = new UpdateItemCommand(_itemId, "New Name", _categoryId, Guid.NewGuid(), null, null, false, false, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.InvalidUom", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClearingMinQuantity_PersistsNull()
    {
        var withThreshold = new UpdateItemCommand(_itemId, "New Name", _categoryId, _uomId, null, null, false, false, 10m, null);
        await CreateHandler().Handle(withThreshold, CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var clearing = new UpdateItemCommand(_itemId, "New Name", _categoryId, _uomId, null, null, false, false, null, null);
        var result = await CreateHandler().Handle(clearing, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = await _fixture.DbContext.Items.FindAsync(_itemId);
        Assert.Null(item!.MinQuantity);
    }

    [Fact]
    public async Task Handle_DuplicateBarcodeAcrossDifferentItem_FailsConflict()
    {
        var otherItem = Item.Create("ITEM2", "Other Item", _categoryId, _uomId, barcode: "111111111111");
        _fixture.DbContext.Items.Add(otherItem);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new UpdateItemCommand(_itemId, "New Name", _categoryId, _uomId, null, null, false, false, null, "111111111111");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.BarcodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_SettingOwnUnchangedBarcode_Succeeds()
    {
        var withBarcode = new UpdateItemCommand(_itemId, "New Name", _categoryId, _uomId, null, null, false, false, null, "222222222222");
        await CreateHandler().Handle(withBarcode, CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var sameBarcodeAgain = new UpdateItemCommand(_itemId, "New Name", _categoryId, _uomId, null, null, false, false, null, "222222222222");
        var result = await CreateHandler().Handle(sameBarcodeAgain, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_SetsUnitsPerCarton_Persists()
    {
        var command = new UpdateItemCommand(_itemId, "New Name", _categoryId, _uomId, null, null, false, false, null, null, 24m);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = await _fixture.DbContext.Items.FindAsync(_itemId);
        Assert.Equal(24m, item!.UnitsPerCarton);
    }

    [Fact]
    public async Task Handle_NonPositiveUnitsPerCarton_ThrowsFromDomain()
    {
        var command = new UpdateItemCommand(_itemId, "New Name", _categoryId, _uomId, null, null, false, false, null, null, 0m);

        await Assert.ThrowsAsync<ArgumentException>(() => CreateHandler().Handle(command, CancellationToken.None));
    }

    public void Dispose() => _fixture.Dispose();
}
