using GreenLand.Application.Features.Billing.BankReconciliations.Commands.AddBankStatementLine;
using GreenLand.Application.Features.Billing.BankReconciliations.Commands.MatchBankStatementLine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class MatchBankStatementLineCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _reconciliationId;
    private readonly Guid _lineId;
    private readonly Guid _depositTransactionId;
    private readonly Guid _otherBankAccountTransactionId;
    private readonly Guid _partialDepositAId;
    private readonly Guid _partialDepositBId;

    public MatchBankStatementLineCommandHandlerTests()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var otherCash = Account.Create("1020", "Bank -- Payroll", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);
        var otherBankAccount = BankAccount.Create("BNK2", "Payroll Account", "First National", "0022", otherCash.Id);

        var entry = JournalEntry.Create(id => $"JE-{id:N}", january.Id, new DateOnly(2026, 1, 15));
        entry.AddLine(JournalEntryLine.Create(cash.Id, 500m, 0m, "USD", 1m, 500m, 0m));
        entry.AddLine(JournalEntryLine.Create(revenue.Id, 0m, 500m, "USD", 1m, 0m, 500m));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        var reconciliation = BankReconciliation.Create(bankAccount.Id, new DateOnly(2026, 1, 31), 500m);
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), "Deposit", 500m, null);

        var deposit = BankTransaction.Create(id => $"BTX-{id:N}", bankAccount.Id, BankTransactionType.Deposit, 500m, new DateOnly(2026, 1, 15), revenue.Id, entry.Id);
        var otherAccountTransaction = BankTransaction.Create(id => $"BTX-{id:N}", otherBankAccount.Id, BankTransactionType.Deposit, 500m, new DateOnly(2026, 1, 15), revenue.Id, entry.Id);
        var partialDepositA = BankTransaction.Create(id => $"BTX-{id:N}", bankAccount.Id, BankTransactionType.Deposit, 300m, new DateOnly(2026, 1, 15), revenue.Id, entry.Id);
        var partialDepositB = BankTransaction.Create(id => $"BTX-{id:N}", bankAccount.Id, BankTransactionType.Deposit, 200m, new DateOnly(2026, 1, 15), revenue.Id, entry.Id);

        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, otherCash, revenue);
        _fixture.DbContext.BankAccounts.AddRange(bankAccount, otherBankAccount);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.BankTransactions.AddRange(deposit, otherAccountTransaction, partialDepositA, partialDepositB);
        _fixture.DbContext.BankReconciliations.Add(reconciliation);
        _fixture.DbContext.SaveChanges();

        _reconciliationId = reconciliation.Id;
        _lineId = line.Id;
        _depositTransactionId = deposit.Id;
        _otherBankAccountTransactionId = otherAccountTransaction.Id;
        _partialDepositAId = partialDepositA.Id;
        _partialDepositBId = partialDepositB.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private MatchBankStatementLineCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    [Fact]
    public async Task Handle_MatchingAmountAndAccount_Succeeds()
    {
        var command = new MatchBankStatementLineCommand(_reconciliationId, _lineId, [_depositTransactionId]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reconciliation = await _fixture.DbContext.BankReconciliations.Include(r => r.StatementLines).ThenInclude(l => l.Matches).FirstAsync(r => r.Id == _reconciliationId);
        var match = Assert.Single(reconciliation.StatementLines.Single().Matches);
        Assert.Equal(_depositTransactionId, match.BankTransactionId);
    }

    [Fact]
    public async Task Handle_MultipleTransactionsSummingToLineAmount_Succeeds()
    {
        var command = new MatchBankStatementLineCommand(_reconciliationId, _lineId, [_partialDepositAId, _partialDepositBId]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reconciliation = await _fixture.DbContext.BankReconciliations.Include(r => r.StatementLines).ThenInclude(l => l.Matches).FirstAsync(r => r.Id == _reconciliationId);
        var matches = reconciliation.StatementLines.Single().Matches;
        Assert.Equal(2, matches.Count);
        Assert.Contains(matches, m => m.BankTransactionId == _partialDepositAId);
        Assert.Contains(matches, m => m.BankTransactionId == _partialDepositBId);
    }

    [Fact]
    public async Task Handle_TransactionFromDifferentBankAccount_Fails()
    {
        var command = new MatchBankStatementLineCommand(_reconciliationId, _lineId, [_otherBankAccountTransactionId]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankStatementLine.WrongBankAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_TransactionAlreadyMatchedToAnotherLine_Fails()
    {
        await CreateHandler().Handle(new MatchBankStatementLineCommand(_reconciliationId, _lineId, [_depositTransactionId]), CancellationToken.None);

        var addResult = await new AddBankStatementLineCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new AddBankStatementLineCommand(_reconciliationId, new DateOnly(2026, 1, 15), null, 500m, null), CancellationToken.None);

        var result = await CreateHandler().Handle(new MatchBankStatementLineCommand(_reconciliationId, addResult.Value, [_depositTransactionId]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankStatementLine.TransactionAlreadyMatched", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_AmountMismatch_Fails()
    {
        var reconciliation = await _fixture.DbContext.BankReconciliations.Include(r => r.StatementLines).FirstAsync(r => r.Id == _reconciliationId);
        var mismatchedLine = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), null, 499m, null);
        _fixture.UnitOfWork.Repository<BankReconciliation>().Update(reconciliation);
        _fixture.DbContext.BankStatementLines.Add(mismatchedLine);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new MatchBankStatementLineCommand(_reconciliationId, mismatchedLine.Id, [_depositTransactionId]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankStatementLine.AmountMismatch", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
