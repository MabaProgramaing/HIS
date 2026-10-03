using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Billing.Currencies;

public class CurrencySeederTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task FreshDatabase_GetsShekelBase_PlusDinarDollarEuro()
    {
        await CurrencySeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();

        var currencies = _fixture.DbContext.Currencies.ToList();
        Assert.Equal(["EUR", "ILS", "JOD", "USD"], currencies.Select(c => c.Code).Order());
        Assert.Equal("ILS", Assert.Single(currencies, c => c.IsBaseCurrency).Code);
        Assert.Equal("ILS", await InventoryCostProjector.BaseCurrencyAsync(_fixture.DbContext, CancellationToken.None));
    }

    [Fact]
    public async Task ExistingBase_IsNeverMoved_AndRerunAddsNothing()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("JOD", "Jordanian Dinar", "JD", 3, isBaseCurrency: true));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await CurrencySeeder.SeedAsync(_fixture.DbContext);
        await CurrencySeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();

        var currencies = _fixture.DbContext.Currencies.ToList();
        Assert.Equal(4, currencies.Count);
        Assert.Equal("JOD", Assert.Single(currencies, c => c.IsBaseCurrency).Code);
    }

    [Fact]
    public async Task NoCurrencyConfigured_FallsBackToShekel()
    {
        Assert.Equal("ILS", await InventoryCostProjector.BaseCurrencyAsync(_fixture.DbContext, CancellationToken.None));
    }

    public void Dispose() => _fixture.Dispose();
}
