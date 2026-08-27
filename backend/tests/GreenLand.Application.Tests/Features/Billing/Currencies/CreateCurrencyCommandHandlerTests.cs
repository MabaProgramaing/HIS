using GreenLand.Application.Features.Billing.Currencies.Commands.CreateCurrency;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Currencies;

public class CreateCurrencyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateCurrencyCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCurrency_CreatesCurrency()
    {
        var command = new CreateCurrencyCommand("USD", "US Dollar", "$", 2, true);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var currency = await _fixture.DbContext.Currencies.FirstAsync(c => c.Id == result.Value);
        Assert.Equal("USD", currency.Code);
        Assert.True(currency.IsBaseCurrency);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateCurrencyCommand("usd", "US Dollar Duplicate", "$", 2, false);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Currency.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_SecondBaseCurrency_FailsWithConflict()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateCurrencyCommand("EUR", "Euro", "€", 2, true);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Currency.BaseCurrencyExists", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
