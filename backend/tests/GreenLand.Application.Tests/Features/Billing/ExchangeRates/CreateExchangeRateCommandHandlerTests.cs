using GreenLand.Application.Features.Billing.ExchangeRates.Commands.CreateExchangeRate;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.ExchangeRates;

public class CreateExchangeRateCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public CreateExchangeRateCommandHandlerTests()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        _fixture.DbContext.Currencies.Add(Currency.Create("EUR", "Euro", "€", 2, isBaseCurrency: false));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateExchangeRateCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidRate_CreatesExchangeRate()
    {
        var command = new CreateExchangeRateCommand("EUR", 1.08m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var rate = await _fixture.DbContext.ExchangeRates.FirstAsync(r => r.Id == result.Value);
        Assert.Equal(1.08m, rate.Rate);
    }

    [Fact]
    public async Task Handle_BaseCurrency_FailsValidation()
    {
        var command = new CreateExchangeRateCommand("USD", 1m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ExchangeRate.IsBaseCurrency", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateEffectiveDate_FailsWithConflict()
    {
        _fixture.DbContext.ExchangeRates.Add(ExchangeRate.Create("EUR", 1.05m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateExchangeRateCommand("EUR", 1.10m, new DateOnly(2026, 1, 1), ExchangeRateSource.Manual);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ExchangeRate.AlreadyExists", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
