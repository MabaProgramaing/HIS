using GreenLand.Application.Features.Billing.Accruals.Commands.CreateAccrual;
using GreenLand.Application.Features.Billing.Accruals.Commands.ReverseAccrual;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Accruals;

/// <summary>Walks an accrual's full lifecycle (Create -> Reverse) through the real command handlers,
/// checking the real posted GL impact at each step -- the same "prove it for real" bar this session's
/// other posting-timing-sensitive slices (Cheques, Petty Cash) set.</summary>
public class AccrualLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _accruedPayableId;
    private readonly Guid _accruedReceivableId;
    private readonly Guid _revenueAccountId;

    public AccrualLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var expense = Account.Create("5000", "Consulting Expense", AccountType.Expense, isPostingAccount: true);
        var accruedPayable = Account.Create("2200", "Accrued Expenses Payable", AccountType.Liability, isPostingAccount: true);
        var accruedReceivable = Account.Create("1250", "Accrued Revenue Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Service Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(expense, accruedPayable, accruedReceivable, revenue);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = january.Id;
        _expenseAccountId = expense.Id;
        _accruedPayableId = accruedPayable.Id;
        _accruedReceivableId = accruedReceivable.Id;
        _revenueAccountId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateAccrualCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ReverseAccrualCommandHandler ReverseHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Create_ExpenseAccrual_PostsJournalEntryDebitingExpenseCreditingAccruedPayable()
    {
        var command = new CreateAccrualCommand(
            AccrualType.ExpenseAccrual, _accruedPayableId, _expenseAccountId, 1500m, _fiscalPeriodId, new DateOnly(2026, 1, 31), "Unbilled consulting");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var accrual = await _fixture.DbContext.Accruals.FirstAsync(a => a.Id == result.Value);
        Assert.Equal(AccrualStatus.Posted, accrual.Status);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == accrual.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);

        var expenseLine = journalEntry.Lines.Single(l => l.AccountId == _expenseAccountId);
        var payableLine = journalEntry.Lines.Single(l => l.AccountId == _accruedPayableId);
        Assert.Equal(1500m, expenseLine.DebitAmount);
        Assert.Equal(1500m, payableLine.CreditAmount);
    }

    [Fact]
    public async Task Create_RevenueAccrual_PostsJournalEntryDebitingAccruedReceivableCreditingRevenue()
    {
        var command = new CreateAccrualCommand(
            AccrualType.RevenueAccrual, _accruedReceivableId, _revenueAccountId, 800m, _fiscalPeriodId, new DateOnly(2026, 1, 31), "Earned but not yet invoiced");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var accrual = await _fixture.DbContext.Accruals.FirstAsync(a => a.Id == result.Value);
        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == accrual.JournalEntryId);

        var receivableLine = journalEntry.Lines.Single(l => l.AccountId == _accruedReceivableId);
        var revenueLine = journalEntry.Lines.Single(l => l.AccountId == _revenueAccountId);
        Assert.Equal(800m, receivableLine.DebitAmount);
        Assert.Equal(800m, revenueLine.CreditAmount);
    }

    [Fact]
    public async Task Create_InactiveAccrualAccount_Fails()
    {
        var account = await _fixture.DbContext.Accounts.FirstAsync(a => a.Id == _accruedPayableId);
        account.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateAccrualCommand(AccrualType.ExpenseAccrual, _accruedPayableId, _expenseAccountId, 100m, _fiscalPeriodId, new DateOnly(2026, 1, 31), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Accrual.InvalidAccrualAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Create_ClosedFiscalPeriod_Fails()
    {
        var period = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        period.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateAccrualCommand(AccrualType.ExpenseAccrual, _accruedPayableId, _expenseAccountId, 100m, _fiscalPeriodId, new DateOnly(2026, 1, 31), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Accrual.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Reverse_PostedAccrual_PostsSwappedReversalAndMarksBothReversed()
    {
        var created = await CreateHandler().Handle(
            new CreateAccrualCommand(AccrualType.ExpenseAccrual, _accruedPayableId, _expenseAccountId, 1500m, _fiscalPeriodId, new DateOnly(2026, 1, 31), null),
            CancellationToken.None);

        var result = await ReverseHandler().Handle(
            new ReverseAccrualCommand(created.Value, _fiscalPeriodId, new DateOnly(2026, 1, 31), "Real invoice arrived"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var accrual = await _fixture.DbContext.Accruals.FirstAsync(a => a.Id == created.Value);
        Assert.Equal(AccrualStatus.Reversed, accrual.Status);
        Assert.Equal(result.Value, accrual.ReversalJournalEntryId);

        var original = await _fixture.DbContext.JournalEntries.FirstAsync(e => e.Id == accrual.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Reversed, original.Status);

        var reversal = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, reversal.Status);
        var expenseLine = reversal.Lines.Single(l => l.AccountId == _expenseAccountId);
        Assert.Equal(1500m, expenseLine.CreditAmount);
    }

    [Fact]
    public async Task Reverse_AlreadyReversedAccrual_Fails()
    {
        var created = await CreateHandler().Handle(
            new CreateAccrualCommand(AccrualType.ExpenseAccrual, _accruedPayableId, _expenseAccountId, 500m, _fiscalPeriodId, new DateOnly(2026, 1, 31), null),
            CancellationToken.None);
        await ReverseHandler().Handle(new ReverseAccrualCommand(created.Value, _fiscalPeriodId, new DateOnly(2026, 1, 31), null), CancellationToken.None);

        var result = await ReverseHandler().Handle(new ReverseAccrualCommand(created.Value, _fiscalPeriodId, new DateOnly(2026, 1, 31), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Accrual.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task Reverse_NonExistentAccrual_Fails()
    {
        var result = await ReverseHandler().Handle(new ReverseAccrualCommand(Guid.NewGuid(), _fiscalPeriodId, new DateOnly(2026, 1, 31), null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Accrual.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
