using GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankTransfer;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankTransactions;

public class RecordBankTransferCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fromBankAccountId;
    private readonly Guid _toBankAccountId;
    private readonly Guid _fiscalPeriodId;

    public RecordBankTransferCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var operatingCash = Account.Create("1010", "Bank -- Operating", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var payrollCash = Account.Create("1020", "Bank -- Payroll", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var fromAccount = BankAccount.Create("BNK1", "Operating Account", "First National", "0011", operatingCash.Id);
        var toAccount = BankAccount.Create("BNK2", "Payroll Account", "First National", "0022", payrollCash.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(operatingCash, payrollCash);
        _fixture.DbContext.BankAccounts.AddRange(fromAccount, toAccount);
        _fixture.DbContext.SaveChanges();

        _fromBankAccountId = fromAccount.Id;
        _toBankAccountId = toAccount.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordBankTransferCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidTransfer_PostsBalancedJournalEntryAndRecordsBothSides()
    {
        var command = new RecordBankTransferCommand(_fromBankAccountId, _toBankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 1000m, "Fund payroll", null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var journalEntry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).FirstAsync(e => e.Id == result.Value);
        Assert.Equal(JournalEntryStatus.Posted, journalEntry.Status);
        Assert.Equal(2, journalEntry.Lines.Count);

        var fromAccount = await _fixture.DbContext.BankAccounts.FirstAsync(a => a.Id == _fromBankAccountId);
        var toAccount = await _fixture.DbContext.BankAccounts.FirstAsync(a => a.Id == _toBankAccountId);

        var creditLine = journalEntry.Lines.Single(l => l.AccountId == fromAccount.GlAccountId);
        Assert.Equal(1000m, creditLine.CreditAmount);
        var debitLine = journalEntry.Lines.Single(l => l.AccountId == toAccount.GlAccountId);
        Assert.Equal(1000m, debitLine.DebitAmount);

        var outbound = await _fixture.DbContext.BankTransactions.SingleAsync(t => t.BankAccountId == _fromBankAccountId);
        Assert.Equal(BankTransactionType.TransferOut, outbound.Type);
        Assert.Equal(1000m, outbound.Amount);
        Assert.Equal(toAccount.GlAccountId, outbound.CounterpartyAccountId);
        Assert.Equal(journalEntry.Id, outbound.JournalEntryId);

        var inbound = await _fixture.DbContext.BankTransactions.SingleAsync(t => t.BankAccountId == _toBankAccountId);
        Assert.Equal(BankTransactionType.TransferIn, inbound.Type);
        Assert.Equal(1000m, inbound.Amount);
        Assert.Equal(fromAccount.GlAccountId, inbound.CounterpartyAccountId);
        Assert.Equal(journalEntry.Id, inbound.JournalEntryId);
    }

    [Fact]
    public async Task Handle_SameFromAndToAccount_Fails()
    {
        var command = new RecordBankTransferCommand(_fromBankAccountId, _fromBankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 1000m, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankTransfer.SameAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InactiveDestinationAccount_Fails()
    {
        var toAccount = await _fixture.DbContext.BankAccounts.FirstAsync(a => a.Id == _toBankAccountId);
        toAccount.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RecordBankTransferCommand(_fromBankAccountId, _toBankAccountId, _fiscalPeriodId, new DateOnly(2026, 1, 15), 1000m, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankTransfer.InvalidToAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
