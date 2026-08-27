using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankDeposit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankTransactions;

public class RecordBankDepositCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _bankAccountId;
    private readonly Guid _offsetAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordBankDepositCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Bank -- Main", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var revenue = Account.Create("4000", "Miscellaneous Income", AccountType.Revenue, isPostingAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(cash, revenue);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.SaveChanges();

        _bankAccountId = bankAccount.Id;
        _offsetAccountId = revenue.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordBankDepositCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidDeposit_PostsBalancedJournalEntryAndRecordsTransaction()
    {
        var command = new RecordBankDepositCommand(_bankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 500m, _offsetAccountId, "Cash sale deposit", null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var transaction = await _fixture.DbContext.BankTransactions.FirstAsync(t => t.Id == result.Value);
        Assert.Equal(BankTransactionType.Deposit, transaction.Type);
        Assert.Equal(500m, transaction.Amount);
        Assert.Equal(_offsetAccountId, transaction.CounterpartyAccountId);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == transaction.JournalEntryId);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal(2, journalEntry.Lines.Count);

        var bankAccount = await _fixture.DbContext.BankAccounts.FirstAsync(a => a.Id == _bankAccountId);
        var cashLine = journalEntry.Lines.Single(l => l.AccountId == bankAccount.GlAccountId);
        Assert.Equal(500m, cashLine.DebitAmount);
        var offsetLine = journalEntry.Lines.Single(l => l.AccountId == _offsetAccountId);
        Assert.Equal(500m, offsetLine.CreditAmount);
    }

    [Fact]
    public async Task Handle_InactiveBankAccount_Fails()
    {
        var bankAccount = await _fixture.DbContext.BankAccounts.FirstAsync(a => a.Id == _bankAccountId);
        bankAccount.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RecordBankDepositCommand(_bankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 500m, _offsetAccountId, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankDeposit.InactiveBankAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ClosedFiscalPeriod_Fails()
    {
        var fiscalPeriod = await _fixture.DbContext.FiscalPeriods.FirstAsync(p => p.Id == _fiscalPeriodId);
        fiscalPeriod.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RecordBankDepositCommand(_bankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 500m, _offsetAccountId, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankDeposit.PeriodClosed", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentBankAccount_Fails()
    {
        var command = new RecordBankDepositCommand(Guid.NewGuid(), _fiscalPeriodId, new DateOnly(2026, 1, 15), 500m, _offsetAccountId, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankDeposit.InvalidBankAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
