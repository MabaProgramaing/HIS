using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class PriceListTests
{
    private static PriceList CreatePriceList() => PriceList.Create("RETAIL", "Retail Price List", Guid.NewGuid());

    [Fact]
    public void Create_ValidPriceList_SetsFieldsAndStartsActiveWithNoLines()
    {
        var currencyId = Guid.NewGuid();
        var priceList = PriceList.Create("retail", " Retail Price List ", currencyId);

        Assert.Equal("RETAIL", priceList.Code);
        Assert.Equal("Retail Price List", priceList.Name);
        Assert.Equal(currencyId, priceList.CurrencyId);
        Assert.True(priceList.IsActive);
        Assert.Empty(priceList.Lines);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => PriceList.Create("", "Retail", Guid.NewGuid()));

    [Fact]
    public void Create_EmptyCurrencyId_Throws() =>
        Assert.Throws<ArgumentException>(() => PriceList.Create("RETAIL", "Retail", Guid.Empty));

    [Fact]
    public void AddLine_ValidLine_AddsItToTheCollection()
    {
        var priceList = CreatePriceList();
        var itemId = Guid.NewGuid();

        var line = priceList.AddLine(itemId, 19.99m, 0m, new DateOnly(2026, 1, 1), null);

        Assert.Single(priceList.Lines);
        Assert.Equal(priceList.Id, line.PriceListId);
        Assert.Equal(itemId, line.ItemId);
        Assert.Equal(19.99m, line.Price);
    }

    [Fact]
    public void AddLine_ZeroPrice_Throws()
    {
        var priceList = CreatePriceList();

        Assert.Throws<ArgumentOutOfRangeException>(() => priceList.AddLine(Guid.NewGuid(), 0m, 0m, new DateOnly(2026, 1, 1), null));
    }

    [Fact]
    public void AddLine_NegativeMinimumQuantity_Throws()
    {
        var priceList = CreatePriceList();

        Assert.Throws<ArgumentOutOfRangeException>(() => priceList.AddLine(Guid.NewGuid(), 10m, -1m, new DateOnly(2026, 1, 1), null));
    }

    [Fact]
    public void AddLine_EffectiveToBeforeEffectiveFrom_Throws()
    {
        var priceList = CreatePriceList();

        Assert.Throws<ArgumentException>(() => priceList.AddLine(Guid.NewGuid(), 10m, 0m, new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void AddLine_OnDeactivatedPriceList_Throws()
    {
        var priceList = CreatePriceList();
        priceList.Deactivate();

        Assert.Throws<InvalidOperationException>(() => priceList.AddLine(Guid.NewGuid(), 10m, 0m, new DateOnly(2026, 1, 1), null));
    }

    [Fact]
    public void Deactivate_ActivePriceList_SetsIsActiveFalse()
    {
        var priceList = CreatePriceList();

        priceList.Deactivate();

        Assert.False(priceList.IsActive);
    }

    [Fact]
    public void Reactivate_DeactivatedPriceList_SetsIsActiveTrue()
    {
        var priceList = CreatePriceList();
        priceList.Deactivate();

        priceList.Reactivate();

        Assert.True(priceList.IsActive);
    }
}
