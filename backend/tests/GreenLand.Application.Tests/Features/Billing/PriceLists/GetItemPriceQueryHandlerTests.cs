using GreenLand.Application.Features.Billing.PriceLists.Queries.GetItemPrice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Billing.PriceLists;

/// <summary>Proves the tier/date resolution arithmetic for real -- the actual value this slice
/// delivers -- the same bar this session's other reconciliation-shaped handlers set (build a
/// realistic multi-tier price list, then assert the exact line that wins for several different
/// quantities/dates, not just that *a* result comes back).</summary>
public class GetItemPriceQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _priceListId;
    private readonly Guid _itemId;

    public GetItemPriceQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var priceList = PriceList.Create("RETAIL", "Retail Price List", currency.Id);

        // Base tier: 10.00 for any quantity, all of 2026.
        priceList.AddLine(item.Id, 10.00m, 0m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        // Bulk tier: 8.50 once 10+ are ordered.
        priceList.AddLine(item.Id, 8.50m, 10m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        // Deeper bulk tier: 7.00 once 50+ are ordered.
        priceList.AddLine(item.Id, 7.00m, 50m, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        // Summer promotion: 6.00 for any quantity, but only in July.
        priceList.AddLine(item.Id, 6.00m, 0m, new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 31));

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

    private GetItemPriceQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_SmallQuantity_ResolvesTheBaseTier()
    {
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, _itemId, 1m, new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(10.00m, result.Value.Price);
    }

    [Fact]
    public async Task Handle_QuantityClearingBulkTier_ResolvesTheBulkTier()
    {
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, _itemId, 10m, new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(8.50m, result.Value.Price);
    }

    [Fact]
    public async Task Handle_QuantityClearingDeeperBulkTier_ResolvesTheDeepestQualifyingTier()
    {
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, _itemId, 100m, new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(7.00m, result.Value.Price);
    }

    [Fact]
    public async Task Handle_QuantityBetweenTiers_ResolvesTheLowerQualifyingTier()
    {
        // 25 clears the 10+ tier but not the 50+ one.
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, _itemId, 25m, new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(8.50m, result.Value.Price);
    }

    [Fact]
    public async Task Handle_DuringPromotionWindow_ThePromotionOutranksTheBaseTierEvenAtLowQuantity()
    {
        // Both the base tier (min qty 0) and the July promotion (min qty 0) apply to a single unit in
        // July -- the promotion wins because it's the more recently effective line for that tier.
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, _itemId, 1m, new DateOnly(2026, 7, 15)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6.00m, result.Value.Price);
    }

    [Fact]
    public async Task Handle_LargeOrderDuringPromotionWindow_TheDeeperBulkTierStillWins()
    {
        // The promotion is a min-qty-0 tier; a 50+ order still qualifies for the deeper, better bulk
        // discount instead, since a higher MinimumQuantity always outranks a lower one.
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, _itemId, 60m, new DateOnly(2026, 7, 15)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(7.00m, result.Value.Price);
    }

    [Fact]
    public async Task Handle_OutsidePromotionWindow_FallsBackToTheBaseTier()
    {
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, _itemId, 1m, new DateOnly(2026, 8, 1)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(10.00m, result.Value.Price);
    }

    [Fact]
    public async Task Handle_DateOutsideAnyLine_Fails()
    {
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, _itemId, 1m, new DateOnly(2025, 1, 1)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PriceListLine.NoMatch", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DifferentItemWithNoLines_Fails()
    {
        var result = await CreateHandler().Handle(new GetItemPriceQuery(_priceListId, Guid.NewGuid(), 1m, new DateOnly(2026, 3, 1)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PriceListLine.NoMatch", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
