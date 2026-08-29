using GreenLand.Application.Features.Billing.FiscalYears.Commands.CloseFiscalYear;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.FiscalYears;

/// <summary>Proves Year-End Closing (spec §117) posts one real Closing Journal Entry -- Revenue
/// Closing, Expense Closing, and the Retained Earnings Transfer folded into a single entry -- before
/// the fiscal year itself is marked Closed, and that it is refused (with nothing persisted) whenever
/// the closing entry couldn't post for real.</summary>
public class CloseFiscalYearCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _cashId;
    private readonly Guid _revenueId;
    private readonly Guid _expenseId;
    private readonly Guid _retainedEarningsId;

    public CloseFiscalYearCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var expense = Account.Create("5000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var retainedEarnings = Account.Create("3900", "Retained Earnings", AccountType.Equity, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.Accounts.AddRange(cash, revenue, expense, retainedEarnings);
        _fixture.DbContext.SaveChanges();

        _cashId = cash.Id;
        _revenueId = revenue.Id;
        _expenseId = expense.Id;
        _retainedEarningsId = retainedEarnings.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CloseFiscalYearCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    private (Guid YearId, Guid PeriodId) CreateYearWithOnePeriod()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var december = FiscalPeriod.Create(fiscalYear.Id, "December", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(december);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (fiscalYear.Id, december.Id);
    }

    private async Task PostAsync(Guid periodId, Guid debitAccountId, Guid creditAccountId, decimal amount, DateOnly date)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", periodId, date);
        entry.AddLine(JournalEntryLine.Create(debitAccountId, amount, 0m, "USD", 1m, amount, 0m));
        entry.AddLine(JournalEntryLine.Create(creditAccountId, 0m, amount, "USD", 1m, 0m, amount));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Close_ProfitableYear_PostsClosingEntryTransferringNetIncomeToRetainedEarnings()
    {
        var (yearId, periodId) = CreateYearWithOnePeriod();
        await PostAsync(periodId, _cashId, _revenueId, 5000m, new DateOnly(2026, 6, 1)); // Dr Cash / Cr Revenue
        await PostAsync(periodId, _expenseId, _cashId, 2000m, new DateOnly(2026, 6, 15)); // Dr Expense / Cr Cash

        var result = await CreateHandler().Handle(new CloseFiscalYearCommand(yearId, _retainedEarningsId, new DateOnly(2026, 12, 31)), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var closingEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FiscalYearClosing");
        Assert.Equal(5000m, closingEntry.Lines.Single(l => l.AccountId == _revenueId).DebitAmount); // Revenue zeroed
        Assert.Equal(2000m, closingEntry.Lines.Single(l => l.AccountId == _expenseId).CreditAmount); // Expense zeroed
        Assert.Equal(3000m, closingEntry.Lines.Single(l => l.AccountId == _retainedEarningsId).CreditAmount); // Net income transferred
        Assert.Equal(closingEntry.Lines.Sum(l => l.DebitAmount), closingEntry.Lines.Sum(l => l.CreditAmount));

        var fiscalYear = await _fixture.DbContext.FiscalYears.AsNoTracking().SingleAsync(y => y.Id == yearId);
        Assert.Equal(FiscalYearStatus.Closed, fiscalYear.Status);
    }

    [Fact]
    public async Task Close_LossMakingYear_DebitsRetainedEarningsForTheLoss()
    {
        var (yearId, periodId) = CreateYearWithOnePeriod();
        await PostAsync(periodId, _cashId, _revenueId, 1000m, new DateOnly(2026, 6, 1));
        await PostAsync(periodId, _expenseId, _cashId, 4000m, new DateOnly(2026, 6, 15));

        var result = await CreateHandler().Handle(new CloseFiscalYearCommand(yearId, _retainedEarningsId, new DateOnly(2026, 12, 31)), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var closingEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FiscalYearClosing");
        Assert.Equal(3000m, closingEntry.Lines.Single(l => l.AccountId == _retainedEarningsId).DebitAmount); // Loss transferred
    }

    [Fact]
    public async Task Close_RevenueExactlyOffsetsExpense_PostsClosingEntryWithNoRetainedEarningsLine()
    {
        var (yearId, periodId) = CreateYearWithOnePeriod();
        await PostAsync(periodId, _cashId, _revenueId, 1000m, new DateOnly(2026, 6, 1));
        await PostAsync(periodId, _expenseId, _cashId, 1000m, new DateOnly(2026, 6, 15));

        var result = await CreateHandler().Handle(new CloseFiscalYearCommand(yearId, _retainedEarningsId, new DateOnly(2026, 12, 31)), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var closingEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.SourceType == "FiscalYearClosing");
        Assert.DoesNotContain(closingEntry.Lines, l => l.AccountId == _retainedEarningsId);
        Assert.Equal(closingEntry.Lines.Sum(l => l.DebitAmount), closingEntry.Lines.Sum(l => l.CreditAmount));
    }

    [Fact]
    public async Task Close_NoRevenueOrExpenseActivity_ClosesTheYearWithoutPostingAnyEntry()
    {
        var (yearId, _) = CreateYearWithOnePeriod();

        var result = await CreateHandler().Handle(new CloseFiscalYearCommand(yearId, _retainedEarningsId, new DateOnly(2026, 12, 31)), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(_fixture.DbContext.JournalEntries);

        var fiscalYear = await _fixture.DbContext.FiscalYears.AsNoTracking().SingleAsync(y => y.Id == yearId);
        Assert.Equal(FiscalYearStatus.Closed, fiscalYear.Status);
    }

    [Fact]
    public async Task Close_AlreadyClosedYear_ReturnsInvalidTransitionAndPostsNothing()
    {
        var (yearId, periodId) = CreateYearWithOnePeriod();
        await PostAsync(periodId, _cashId, _revenueId, 1000m, new DateOnly(2026, 6, 1));

        var firstClose = await CreateHandler().Handle(new CloseFiscalYearCommand(yearId, _retainedEarningsId, new DateOnly(2026, 12, 31)), CancellationToken.None);
        Assert.True(firstClose.IsSuccess);

        var secondClose = await CreateHandler().Handle(new CloseFiscalYearCommand(yearId, _retainedEarningsId, new DateOnly(2026, 12, 31)), CancellationToken.None);

        Assert.True(secondClose.IsFailure);
        Assert.Equal("FiscalYear.InvalidTransition", secondClose.FirstError.Code);
        Assert.Equal(2, _fixture.DbContext.JournalEntries.Count()); // the setup entry + the first close's own entry -- the second attempt posted nothing more
    }

    [Fact]
    public async Task Close_NoFiscalPeriods_ReturnsValidationError()
    {
        var fiscalYear = FiscalYear.Create("FY2027", "Fiscal Year 2027", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31));
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CloseFiscalYearCommand(fiscalYear.Id, _retainedEarningsId, new DateOnly(2027, 12, 31)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FiscalYear.NoPeriods", result.FirstError.Code);
    }

    [Fact]
    public async Task Close_LastPeriodAlreadyClosed_ReturnsValidationError()
    {
        var (yearId, periodId) = CreateYearWithOnePeriod();
        await PostAsync(periodId, _cashId, _revenueId, 1000m, new DateOnly(2026, 6, 1));

        var period = await _fixture.DbContext.FiscalPeriods.FindAsync(periodId);
        period!.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CloseFiscalYearCommand(yearId, _retainedEarningsId, new DateOnly(2026, 12, 31)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FiscalYear.LastPeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Close_InactiveRetainedEarningsAccount_ReturnsValidationError()
    {
        var (yearId, periodId) = CreateYearWithOnePeriod();
        await PostAsync(periodId, _cashId, _revenueId, 1000m, new DateOnly(2026, 6, 1));

        var inactiveAccount = Account.Create("3901", "Retired Retained Earnings", AccountType.Equity, isPostingAccount: true);
        inactiveAccount.Deactivate();
        _fixture.DbContext.Accounts.Add(inactiveAccount);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CloseFiscalYearCommand(yearId, inactiveAccount.Id, new DateOnly(2026, 12, 31)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FiscalYear.InvalidRetainedEarningsAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Close_NonExistentFiscalYear_ReturnsNotFound()
    {
        var result = await CreateHandler().Handle(new CloseFiscalYearCommand(Guid.NewGuid(), _retainedEarningsId, new DateOnly(2026, 12, 31)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("FiscalYear.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
