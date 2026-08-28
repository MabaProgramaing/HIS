using GreenLand.Application.Features.Billing.PriceLists.Commands.CreatePriceList;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.PriceLists;

public class CreatePriceListCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _currencyId;

    public CreatePriceListCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.SaveChanges();

        _currencyId = currency.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreatePriceListCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesActivePriceList()
    {
        var command = new CreatePriceListCommand("RETAIL", "Retail Price List", _currencyId);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var priceList = _fixture.DbContext.PriceLists.Single(p => p.Id == result.Value);
        Assert.Equal("RETAIL", priceList.Code);
        Assert.True(priceList.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateCode_Fails()
    {
        await CreateHandler().Handle(new CreatePriceListCommand("RETAIL", "A", _currencyId), CancellationToken.None);

        var result = await CreateHandler().Handle(new CreatePriceListCommand("retail", "B", _currencyId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PriceList.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentCurrency_Fails()
    {
        var command = new CreatePriceListCommand("RETAIL", "Retail", Guid.NewGuid());

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PriceList.InvalidCurrency", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
