using GreenLand.Application.Features.Billing.PriceLists.Commands.AddPriceListLine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PriceLists;

public class AddPriceListLineCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _priceListId;
    private readonly Guid _itemId;

    public AddPriceListLineCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var priceList = PriceList.Create("RETAIL", "Retail Price List", currency.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.PriceLists.Add(priceList);
        _fixture.DbContext.SaveChanges();

        _priceListId = priceList.Id;
        _itemId = item.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private AddPriceListLineCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidLine_AddsItToThePriceList()
    {
        var command = new AddPriceListLineCommand(_priceListId, _itemId, 19.99m, 0m, new DateOnly(2026, 1, 1), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var priceList = await _fixture.DbContext.PriceLists.Include(p => p.Lines).FirstAsync(p => p.Id == _priceListId);
        var line = Assert.Single(priceList.Lines);
        Assert.Equal(result.Value, line.Id);
        Assert.Equal(19.99m, line.Price);
    }

    [Fact]
    public async Task Handle_NonExistentItem_Fails()
    {
        var command = new AddPriceListLineCommand(_priceListId, Guid.NewGuid(), 19.99m, 0m, new DateOnly(2026, 1, 1), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PriceListLine.InvalidItem", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentPriceList_Fails()
    {
        var command = new AddPriceListLineCommand(Guid.NewGuid(), _itemId, 19.99m, 0m, new DateOnly(2026, 1, 1), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PriceListLine.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
