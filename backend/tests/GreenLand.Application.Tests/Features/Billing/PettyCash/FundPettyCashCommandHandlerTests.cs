using GreenLand.Application.Features.Billing.PettyCash.Commands.FundPettyCash;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PettyCash;

public class FundPettyCashCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fundId;
    private readonly Guid _bankAccountId;
    private readonly Guid _fiscalPeriodId;

    public FundPettyCashCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var bank = Account.Create("1010", "Bank", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var pettyCash = Account.Create("1050", "Petty Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var fund = PettyCashFund.Create("PCF1", "Front Desk Fund", "Jane Doe", pettyCash.Id, 500m);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(bank, pettyCash);
        _fixture.DbContext.PettyCashFunds.Add(fund);
        _fixture.DbContext.SaveChanges();

        _fundId = fund.Id;
        _bankAccountId = bank.Id;
        _fiscalPeriodId = january.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private FundPettyCashCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_InactiveFund_Fails()
    {
        var fund = await _fixture.DbContext.PettyCashFunds.FirstAsync(f => f.Id == _fundId);
        fund.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new FundPettyCashCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 2), 500m, _bankAccountId, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PettyCashFunding.InactiveFund", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentSourceAccount_Fails()
    {
        var command = new FundPettyCashCommand(_fundId, _fiscalPeriodId, new DateOnly(2026, 1, 2), 500m, Guid.NewGuid(), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PettyCashFunding.InvalidSourceAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
