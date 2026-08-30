using GreenLand.Application.Features.Billing.Reports.Queries.GetStatementOfChangesInEquity;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetStatementOfChangesInEquityQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _cashId;
    private readonly Guid _equityId;
    private readonly Guid _revenueId;
    private readonly Guid _expenseId;

    public GetStatementOfChangesInEquityQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var equity = Account.Create("3000", "Owner's Equity", AccountType.Equity, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, equity, revenue, expense);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _cashId = cash.Id;
        _equityId = equity.Id;
        _revenueId = revenue.Id;
        _expenseId = expense.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetStatementOfChangesInEquityQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ContributionAndNetIncome_ShowsEquityActivitySeparateFromUnclosedNetIncome()
    {
        // Owner injects 1000 cash as equity: Dr Cash 1000 / Cr Equity 1000.
        var contributionEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 5));
        contributionEntry.AddLine(JournalEntryLine.Create(_cashId, 1000m, 0m, "USD", 1m, 1000m, 0m));
        contributionEntry.AddLine(JournalEntryLine.Create(_equityId, 0m, 1000m, "USD", 1m, 0m, 1000m));
        contributionEntry.SubmitForApproval();
        contributionEntry.Approve();
        contributionEntry.Post(DateTimeOffset.UtcNow);

        // A sale and an expense: Net Income should be 500 - 200 = 300.
        var revenueEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 10));
        revenueEntry.AddLine(JournalEntryLine.Create(_cashId, 500m, 0m, "USD", 1m, 500m, 0m));
        revenueEntry.AddLine(JournalEntryLine.Create(_revenueId, 0m, 500m, "USD", 1m, 0m, 500m));
        revenueEntry.SubmitForApproval();
        revenueEntry.Approve();
        revenueEntry.Post(DateTimeOffset.UtcNow);

        var expenseEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 15));
        expenseEntry.AddLine(JournalEntryLine.Create(_expenseId, 200m, 0m, "USD", 1m, 200m, 0m));
        expenseEntry.AddLine(JournalEntryLine.Create(_cashId, 0m, 200m, "USD", 1m, 0m, 200m));
        expenseEntry.SubmitForApproval();
        expenseEntry.Approve();
        expenseEntry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.AddRange(contributionEntry, revenueEntry, expenseEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetStatementOfChangesInEquityQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var equityLine = Assert.Single(result.Value.EquityAccounts);
        Assert.Equal(_equityId, equityLine.AccountId);
        Assert.Equal(0m, equityLine.BeginningBalance);
        Assert.Equal(1000m, equityLine.PeriodActivity);
        Assert.Equal(1000m, equityLine.EndingBalance);

        Assert.Equal(0m, result.Value.TotalBeginningEquity);
        Assert.Equal(1000m, result.Value.TotalPeriodActivity);
        Assert.Equal(1000m, result.Value.TotalEndingEquity);
        Assert.Equal(300m, result.Value.NetIncomeForPeriod);
        Assert.Equal(1300m, result.Value.ImpliedEndingEquityIfClosed);
    }

    [Fact]
    public async Task Handle_PriorFiscalYearHasEquityActivity_CarriesRealBeginningBalanceForward()
    {
        // A prior fiscal year (2025): Dr Cash 800 / Cr Equity 800.
        var fiscalYear2025 = FiscalYear.Create("FY2025", "Fiscal Year 2025", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31));
        var december2025 = FiscalPeriod.Create(fiscalYear2025.Id, "December 2025", new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 31));
        _fixture.DbContext.FiscalYears.Add(fiscalYear2025);
        _fixture.DbContext.FiscalPeriods.Add(december2025);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var priorYearEntry = JournalEntry.Create(id => $"JE-{id:N}", december2025.Id, new DateOnly(2025, 12, 15));
        priorYearEntry.AddLine(JournalEntryLine.Create(_cashId, 800m, 0m, "USD", 1m, 800m, 0m));
        priorYearEntry.AddLine(JournalEntryLine.Create(_equityId, 0m, 800m, "USD", 1m, 0m, 800m));
        priorYearEntry.SubmitForApproval();
        priorYearEntry.Approve();
        priorYearEntry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(priorYearEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // This fiscal year (2026, January): a further 200 contribution.
        var currentYearEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 10));
        currentYearEntry.AddLine(JournalEntryLine.Create(_cashId, 200m, 0m, "USD", 1m, 200m, 0m));
        currentYearEntry.AddLine(JournalEntryLine.Create(_equityId, 0m, 200m, "USD", 1m, 0m, 200m));
        currentYearEntry.SubmitForApproval();
        currentYearEntry.Approve();
        currentYearEntry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(currentYearEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetStatementOfChangesInEquityQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var equityLine = Assert.Single(result.Value.EquityAccounts);
        Assert.Equal(800m, equityLine.BeginningBalance); // carried forward from FY2025, not zero
        Assert.Equal(200m, equityLine.PeriodActivity); // only this fiscal year's own contribution
        Assert.Equal(1000m, equityLine.EndingBalance);
    }

    [Fact]
    public async Task Handle_NonExistentPeriod_Fails()
    {
        var result = await CreateHandler().Handle(new GetStatementOfChangesInEquityQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("StatementOfChangesInEquity.PeriodNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
