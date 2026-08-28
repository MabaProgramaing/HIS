using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class PriceListLineTests
{
    private static PriceListLine CreateLine(decimal minimumQuantity = 0m, DateOnly? effectiveFrom = null, DateOnly? effectiveTo = null, Guid? itemId = null)
    {
        var priceList = PriceList.Create("RETAIL", "Retail", Guid.NewGuid());
        return priceList.AddLine(itemId ?? Guid.NewGuid(), 10m, minimumQuantity, effectiveFrom ?? new DateOnly(2026, 1, 1), effectiveTo);
    }

    [Fact]
    public void AppliesTo_MatchingItemQuantityAndDate_ReturnsTrue()
    {
        var itemId = Guid.NewGuid();
        var line = CreateLine(minimumQuantity: 5m, effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: new DateOnly(2026, 12, 31), itemId: itemId);

        Assert.True(line.AppliesTo(itemId, 10m, new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void AppliesTo_DifferentItem_ReturnsFalse()
    {
        var line = CreateLine(itemId: Guid.NewGuid());

        Assert.False(line.AppliesTo(Guid.NewGuid(), 10m, new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void AppliesTo_QuantityBelowMinimum_ReturnsFalse()
    {
        var itemId = Guid.NewGuid();
        var line = CreateLine(minimumQuantity: 10m, itemId: itemId);

        Assert.False(line.AppliesTo(itemId, 5m, new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void AppliesTo_QuantityExactlyAtMinimum_ReturnsTrue()
    {
        var itemId = Guid.NewGuid();
        var line = CreateLine(minimumQuantity: 10m, itemId: itemId);

        Assert.True(line.AppliesTo(itemId, 10m, new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void AppliesTo_BeforeEffectiveFrom_ReturnsFalse()
    {
        var itemId = Guid.NewGuid();
        var line = CreateLine(effectiveFrom: new DateOnly(2026, 6, 1), itemId: itemId);

        Assert.False(line.AppliesTo(itemId, 1m, new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void AppliesTo_AfterEffectiveTo_ReturnsFalse()
    {
        var itemId = Guid.NewGuid();
        var line = CreateLine(effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: new DateOnly(2026, 6, 30), itemId: itemId);

        Assert.False(line.AppliesTo(itemId, 1m, new DateOnly(2026, 7, 1)));
    }

    [Fact]
    public void AppliesTo_NullEffectiveTo_NeverExpires()
    {
        var itemId = Guid.NewGuid();
        var line = CreateLine(effectiveFrom: new DateOnly(2026, 1, 1), effectiveTo: null, itemId: itemId);

        Assert.True(line.AppliesTo(itemId, 1m, new DateOnly(2099, 1, 1)));
    }
}
