using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankWithdrawal;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankTransactions;

public class RecordBankWithdrawalCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _bankAccountId;
    private readonly Guid _offsetAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordBankWithdrawalCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Bank -- Main", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var expense = Account.Create("6100", "Bank Fees", AccountType.Expense, isPostingAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(cash, expense);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.SaveChanges();

        _bankAccountId = bankAccount.Id;
        _offsetAccountId = expense.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordBankWithdrawalCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidWithdrawal_PostsBalancedJournalEntryAndRecordsTransaction()
    {
        var command = new RecordBankWithdrawalCommand(_bankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 75m, _offsetAccountId, "Monthly bank fee", null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transaction = await _fixture.DbContext.BankTransactions.FirstAsync(t => t.Id == result.Value);
        Assert.Equal(BankTransactionType.Withdrawal, transaction.Type);
        Assert.Equal(75m, transaction.Amount);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == transaction.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);

        var bankAccount = await _fixture.DbContext.BankAccounts.FirstAsync(a => a.Id == _bankAccountId);
        var offsetLine = journalEntry.Lines.Single(l => l.AccountId == _offsetAccountId);
        Assert.Equal(75m, offsetLine.DebitAmount);
        var cashLine = journalEntry.Lines.Single(l => l.AccountId == bankAccount.GlAccountId);
        Assert.Equal(75m, cashLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_InactiveBankAccount_Fails()
    {
        var bankAccount = await _fixture.DbContext.BankAccounts.FirstAsync(a => a.Id == _bankAccountId);
        bankAccount.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RecordBankWithdrawalCommand(_bankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 75m, _offsetAccountId, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankWithdrawal.InactiveBankAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InvalidOffsetAccount_Fails()
    {
        var command = new RecordBankWithdrawalCommand(_bankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 75m, Guid.NewGuid(), null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankWithdrawal.InvalidOffsetAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
