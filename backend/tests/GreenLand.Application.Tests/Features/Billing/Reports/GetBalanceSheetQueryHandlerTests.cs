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
    private readonly Guid _expenseId;
    private readonly Guid _inventoryId;

    public GetBalanceSheetQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var equity = Account.Create("3000", "Owner's Equity", AccountType.Equity, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var inventory = Account.Create("1200", "Inventory", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, payable, equity, revenue, expense, inventory);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _cashId = cash.Id;
        _payableId = payable.Id;
        _equityId = equity.Id;
        _revenueId = revenue.Id;
        _expenseId = expense.Id;
        _inventoryId = inventory.Id;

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

        // A purchase on credit: Dr Inventory / Cr Payable, proving Payable's own sign convention
        // without touching Revenue (which would otherwise feed the Current Year Earnings line below).
        var payableEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 10));
        payableEntry.AddLine(JournalEntryLine.Create(_inventoryId, 300m, 0m, "USD", 1m, 300m, 0m));
        payableEntry.AddLine(JournalEntryLine.Create(_payableId, 0m, 300m, "USD", 1m, 0m, 300m));
        payableEntry.SubmitForApproval();
        payableEntry.Approve();
        payableEntry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.AddRange(equityEntry, payableEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetBalanceSheetQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var cashLine = Assert.Single(result.Value.Assets, l => l.AccountId == _cashId);
        Assert.Equal(1000m, cashLine.Balance);
        var inventoryLine = Assert.Single(result.Value.Assets, l => l.AccountId == _inventoryId);
        Assert.Equal(300m, inventoryLine.Balance);
        Assert.Equal(1300m, result.Value.TotalAssets);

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
    public async Task Handle_WithRevenueAndExpenseActivity_AddsCurrentYearEarningsLineAndBalances()
    {
        // Owner injects 1000 cash as equity: Dr Cash 1000 / Cr Equity 1000.
        var equityEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 5));
        equityEntry.AddLine(JournalEntryLine.Create(_cashId, 1000m, 0m, "USD", 1m, 1000m, 0m));
        equityEntry.AddLine(JournalEntryLine.Create(_equityId, 0m, 1000m, "USD", 1m, 0m, 1000m));
        equityEntry.SubmitForApproval();
        equityEntry.Approve();
        equityEntry.Post(DateTimeOffset.UtcNow);

        // A cash sale: Dr Cash 500 / Cr Revenue 500.
        var saleEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 10));
        saleEntry.AddLine(JournalEntryLine.Create(_cashId, 500m, 0m, "USD", 1m, 500m, 0m));
        saleEntry.AddLine(JournalEntryLine.Create(_revenueId, 0m, 500m, "USD", 1m, 0m, 500m));
        saleEntry.SubmitForApproval();
        saleEntry.Approve();
        saleEntry.Post(DateTimeOffset.UtcNow);

        // A cash expense: Dr Expense 200 / Cr Cash 200.
        var expenseEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 15));
        expenseEntry.AddLine(JournalEntryLine.Create(_expenseId, 200m, 0m, "USD", 1m, 200m, 0m));
        expenseEntry.AddLine(JournalEntryLine.Create(_cashId, 0m, 200m, "USD", 1m, 0m, 200m));
        expenseEntry.SubmitForApproval();
        expenseEntry.Approve();
        expenseEntry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.AddRange(equityEntry, saleEntry, expenseEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetBalanceSheetQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // Cash: 1000 + 500 - 200 = 1300.
        Assert.Equal(1300m, result.Value.TotalAssets);

        var earningsLine = Assert.Single(result.Value.Equity, l => l.AccountName == "Current Year Earnings");
        Assert.Equal(300m, earningsLine.Balance); // 500 revenue - 200 expense
        Assert.Equal(1300m, result.Value.TotalEquity); // 1000 owner's equity + 300 current year earnings

        // The balance sheet actually balances: Assets = Liabilities + Equity.
        Assert.Equal(result.Value.TotalAssets, result.Value.TotalLiabilities + result.Value.TotalEquity);
    }

    [Fact]
    public async Task Handle_NoRevenueOrExpenseActivity_OmitsCurrentYearEarningsLine()
    {
        var equityEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 5));
        equityEntry.AddLine(JournalEntryLine.Create(_cashId, 1000m, 0m, "USD", 1m, 1000m, 0m));
        equityEntry.AddLine(JournalEntryLine.Create(_equityId, 0m, 1000m, "USD", 1m, 0m, 1000m));
        equityEntry.SubmitForApproval();
        equityEntry.Approve();
        equityEntry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.Add(equityEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetBalanceSheetQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(result.Value.Equity, l => l.AccountName == "Current Year Earnings");
    }

    [Fact]
    public async Task Handle_PriorFiscalYearHasActivity_CarriesAssetLiabilityEquityBalancesForward()
    {
        // A prior fiscal year (2025) with its own posted activity: Dr Cash 1000 / Cr Equity 1000.
        var fiscalYear2025 = FiscalYear.Create("FY2025", "Fiscal Year 2025", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31));
        var december2025 = FiscalPeriod.Create(fiscalYear2025.Id, "December 2025", new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 31));
        _fixture.DbContext.FiscalYears.Add(fiscalYear2025);
        _fixture.DbContext.FiscalPeriods.Add(december2025);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var priorYearEntry = JournalEntry.Create(id => $"JE-{id:N}", december2025.Id, new DateOnly(2025, 12, 15));
        priorYearEntry.AddLine(JournalEntryLine.Create(_cashId, 1000m, 0m, "USD", 1m, 1000m, 0m));
        priorYearEntry.AddLine(JournalEntryLine.Create(_equityId, 0m, 1000m, "USD", 1m, 0m, 1000m));
        priorYearEntry.SubmitForApproval();
        priorYearEntry.Approve();
        priorYearEntry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(priorYearEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // This fiscal year (2026, January): a further 300 purchase on credit -- no Revenue/Expense at all.
        var payableEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 10));
        payableEntry.AddLine(JournalEntryLine.Create(_inventoryId, 300m, 0m, "USD", 1m, 300m, 0m));
        payableEntry.AddLine(JournalEntryLine.Create(_payableId, 0m, 300m, "USD", 1m, 0m, 300m));
        payableEntry.SubmitForApproval();
        payableEntry.Approve();
        payableEntry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(payableEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetBalanceSheetQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // Cash carries forward from FY2025 even though nothing touched it in FY2026's own January period.
        var cashLine = Assert.Single(result.Value.Assets, l => l.AccountId == _cashId);
        Assert.Equal(1000m, cashLine.Balance);
        var equityLine = Assert.Single(result.Value.Equity, l => l.AccountId == _equityId);
        Assert.Equal(1000m, equityLine.Balance);

        Assert.Equal(1300m, result.Value.TotalAssets); // 1000 carried-forward cash + 300 this year's inventory
        Assert.Equal(300m, result.Value.TotalLiabilities);
        Assert.Equal(1000m, result.Value.TotalEquity); // no Revenue/Expense this year, so no Current Year Earnings line
        Assert.Equal(result.Value.TotalAssets, result.Value.TotalLiabilities + result.Value.TotalEquity);
    }

    [Fact]
    public async Task Handle_PriorFiscalYearHasUnclosedIncome_SurfacesItOnCurrentYearEarningsLine()
    {
        // A prior fiscal year (2025) with its own posted Revenue -- and never closed.
        var fiscalYear2025 = FiscalYear.Create("FY2025", "Fiscal Year 2025", new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31));
        var december2025 = FiscalPeriod.Create(fiscalYear2025.Id, "December 2025", new DateOnly(2025, 12, 1), new DateOnly(2025, 12, 31));
        _fixture.DbContext.FiscalYears.Add(fiscalYear2025);
        _fixture.DbContext.FiscalPeriods.Add(december2025);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var priorYearSale = JournalEntry.Create(id => $"JE-{id:N}", december2025.Id, new DateOnly(2025, 12, 15));
        priorYearSale.AddLine(JournalEntryLine.Create(_cashId, 500m, 0m, "USD", 1m, 500m, 0m));
        priorYearSale.AddLine(JournalEntryLine.Create(_revenueId, 0m, 500m, "USD", 1m, 0m, 500m));
        priorYearSale.SubmitForApproval();
        priorYearSale.Approve();
        priorYearSale.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(priorYearSale);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // This fiscal year (2026, January): unrelated activity, no Revenue/Expense of its own.
        var payableEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 10));
        payableEntry.AddLine(JournalEntryLine.Create(_inventoryId, 300m, 0m, "USD", 1m, 300m, 0m));
        payableEntry.AddLine(JournalEntryLine.Create(_payableId, 0m, 300m, "USD", 1m, 0m, 300m));
        payableEntry.SubmitForApproval();
        payableEntry.Approve();
        payableEntry.Post(DateTimeOffset.UtcNow);
        _fixture.DbContext.JournalEntries.Add(payableEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetBalanceSheetQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // FY2025's own 500 of Revenue was never closed into Retained Earnings -- it must still
        // surface as unclosed income even when viewed from FY2026's own report, or the balance sheet
        // would be short by exactly that amount.
        var earningsLine = Assert.Single(result.Value.Equity, l => l.AccountName == "Current Year Earnings");
        Assert.Equal(500m, earningsLine.Balance);
        Assert.Equal(result.Value.TotalAssets, result.Value.TotalLiabilities + result.Value.TotalEquity);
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
