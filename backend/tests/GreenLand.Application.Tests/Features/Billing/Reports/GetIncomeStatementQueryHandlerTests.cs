using GreenLand.Application.Features.Billing.Reports.Queries.GetIncomeStatement;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

public class GetIncomeStatementQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _cashId;
    private readonly Guid _revenueId;
    private readonly Guid _expenseId;

    public GetIncomeStatementQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, revenue, expense);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _cashId = cash.Id;
        _revenueId = revenue.Id;
        _expenseId = expense.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private readonly FakeCurrentUserService _user = new();

    private GetIncomeStatementQueryHandler CreateHandler() => new(_fixture.DbContext, _user);

    [Fact]
    public async Task Handle_RevenueAndExpense_ComputesNetIncomeCorrectly()
    {
        var salesEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 10));
        salesEntry.AddLine(JournalEntryLine.Create(_cashId, 800m, 0m, "USD", 1m, 800m, 0m));
        salesEntry.AddLine(JournalEntryLine.Create(_revenueId, 0m, 800m, "USD", 1m, 0m, 800m));
        salesEntry.SubmitForApproval();
        salesEntry.Approve();
        salesEntry.Post(DateTimeOffset.UtcNow);

        var expenseEntry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, new DateOnly(2026, 1, 20));
        expenseEntry.AddLine(JournalEntryLine.Create(_expenseId, 300m, 0m, "USD", 1m, 300m, 0m));
        expenseEntry.AddLine(JournalEntryLine.Create(_cashId, 0m, 300m, "USD", 1m, 0m, 300m));
        expenseEntry.SubmitForApproval();
        expenseEntry.Approve();
        expenseEntry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.AddRange(salesEntry, expenseEntry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetIncomeStatementQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var revenueLine = Assert.Single(result.Value.Revenue);
        Assert.Equal(_revenueId, revenueLine.AccountId);
        Assert.Equal(800m, revenueLine.Amount);
        Assert.Equal(800m, result.Value.TotalRevenue);

        var expenseLine = Assert.Single(result.Value.Expenses);
        Assert.Equal(_expenseId, expenseLine.AccountId);
        Assert.Equal(300m, expenseLine.Amount);
        Assert.Equal(300m, result.Value.TotalExpenses);

        Assert.Equal(500m, result.Value.NetIncome);
        Assert.DoesNotContain(result.Value.Revenue, l => l.AccountId == _cashId);
        Assert.DoesNotContain(result.Value.Expenses, l => l.AccountId == _cashId);
    }

    [Fact]
    public async Task Handle_NonExistentPeriod_Fails()
    {
        var result = await CreateHandler().Handle(new GetIncomeStatementQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("IncomeStatement.PeriodNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithoutViewNetProfit_WithholdsNetIncome()
    {
        _user.GrantedPermissions = ["billing:journal-entries:read"];

        var result = await CreateHandler().Handle(new GetIncomeStatementQuery(_januaryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.NetIncome);
    }

    public void Dispose() => _fixture.Dispose();
}
