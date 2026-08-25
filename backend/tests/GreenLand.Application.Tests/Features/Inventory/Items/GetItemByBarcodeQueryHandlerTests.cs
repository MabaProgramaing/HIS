using GreenLand.Application.Features.Inventory.Items.Queries.GetItemByBarcode;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Items;

public class GetItemByBarcodeQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private GetItemByBarcodeQueryHandler CreateHandler() => new(_fixture.DbContext);

    private (ItemCategory Category, UnitOfMeasure Uom) SeedLookups()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.SaveChanges();
        return (category, uom);
    }

    [Fact]
    public async Task Handle_KnownBarcode_ReturnsMatchingItem()
    {
        var (category, uom) = SeedLookups();
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id, null, null, false, false, null, "1234567890123");
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetItemByBarcodeQuery("1234567890123"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(item.Id, result.Value.Id);
        Assert.Equal("ITEM1", result.Value.Code);
    }

    [Fact]
    public async Task Handle_UnknownBarcode_FailsNotFound()
    {
        SeedLookups();

        var result = await CreateHandler().Handle(new GetItemByBarcodeQuery("no-such-barcode"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.NotFoundByBarcode", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_BarcodeWithSurroundingWhitespace_IsTrimmedAndMatches()
    {
        var (category, uom) = SeedLookups();
        var item = Item.Create("ITEM2", "Item Two", category.Id, uom.Id, null, null, false, false, null, "9998887776665");
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetItemByBarcodeQuery("  9998887776665  "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(item.Id, result.Value.Id);
    }

    [Fact]
    public async Task Handle_ItemWithNoBarcode_IsNotMatchedByEmptySearch()
    {
        var (category, uom) = SeedLookups();
        var item = Item.Create("ITEM3", "Item Three", category.Id, uom.Id, null, null, false, false, null, null);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var result = await CreateHandler().Handle(new GetItemByBarcodeQuery(""), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Item.NotFoundByBarcode", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
