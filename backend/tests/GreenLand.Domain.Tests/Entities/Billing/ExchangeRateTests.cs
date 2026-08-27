using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class ExchangeRateTests
{
    [Fact]
    public void Create_ValidRate_Succeeds()
    {
        var rate = ExchangeRate.Create("eur", 1.08m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual);

        Assert.Equal("EUR", rate.CurrencyCode);
        Assert.Equal(1.08m, rate.Rate);
    }

    [Fact]
    public void Create_WithZeroRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExchangeRate.Create("EUR", 0m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
    }

    [Fact]
    public void Create_WithNegativeRate_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExchangeRate.Create("EUR", -1m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
    }

    [Fact]
    public void Create_WithInvalidCurrencyCode_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ExchangeRate.Create("EU", 1.08m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
    }
}
