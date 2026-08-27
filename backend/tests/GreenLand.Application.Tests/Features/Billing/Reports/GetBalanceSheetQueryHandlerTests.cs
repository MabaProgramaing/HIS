using GreenLand.Application.Features.Billing.Reports.Queries.GetBalanceSheet;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetBalanceSheetQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _cashId;
    private readonly Guid _payableId;
    private readonly Guid _equityId;
    private readonly Guid _revenueId;

    public GetBalanceSheetQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var equity = Account.Create("3000", "Owner's Equity", AccountType.Equity, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, payable, equity, revenue);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _cashId = cash.Id;
        _payableId = payable.Id;
        _equityId = equity.Id;
        _revenueId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetBalanceSheetQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_MixOfAccountTypes_SplitsIntoSectionsWithPositiveNaturalBalances()
    {
        // Owner injects 1000 cash as equity: Dr Cash 1000 / Cr Equity 1000.
        var equityEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 5));
        equityEntry.AddLine(JournalEntryLine.Create(_cashId, 1000m, 0m, "USD", 1m, 1000m, 0m));
        equityEntry.AddLine(JournalEntryLine.Create(_equityId, 0m, 1000m, "USD", 1m, 0m, 1000m));
        equityEntry.SubmitForApproval();
        equityEntry.Approve();
        equityEntry.Post(DateTimeOffset.UtcNow);

        // A purchase on credit: Dr Cash... no, Dr some asset isn't modeled here, just exercise Payable directly:
        // an expense on account would normally hit Expense/Payable, but for this test just prove Payable's
        // own sign convention with a plain Dr Cash (drawn down) / Cr Payable line.
        var payableEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 10));
        payableEntry.AddLine(JournalEntryLine.Create(_revenueId, 300m, 0m, "USD", 1m, 300m, 0m));
        payableEntry.AddLine(JournalEntryLine.Create(_payableId, 0m, 300m, "USD", 1m, 0m, 300m));
        payableEntry.SubmitForApproval();
        payableEntry.Approve();
        payableEntry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.AddRange(equityEntry, payableEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetBalanceSheetQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var assetLine = Assert.Single(result.Value.Assets);
        Assert.Equal(_cashId, assetLine.AccountId);
        Assert.Equal(1000m, assetLine.Balance);
        Assert.Equal(1000m, result.Value.TotalAssets);

        var liabilityLine = Assert.Single(result.Value.Liabilities);
        Assert.Equal(_payableId, liabilityLine.AccountId);
        Assert.Equal(300m, liabilityLine.Balance);
        Assert.Equal(300m, result.Value.TotalLiabilities);

        var equityLine = Assert.Single(result.Value.Equity);
        Assert.Equal(_equityId, equityLine.AccountId);
        Assert.Equal(1000m, equityLine.Balance);
        Assert.Equal(1000m, result.Value.TotalEquity);

        Assert.DoesNotContain(result.Value.Assets, l => l.AccountId == _revenueId);
        Assert.DoesNotContain(result.Value.Liabilities, l => l.AccountId == _revenueId);
        Assert.DoesNotContain(result.Value.Equity, l => l.AccountId == _revenueId);
    }

    [Fact]
    public async Task Handle_NonExistentPeriod_Fails()
    {
        var result = await CreateHandler().Handle(new GetBalanceSheetQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BalanceSheet.PeriodNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
