using GreenLand.Application.Features.Billing.BankReconciliations.Commands.UnmatchBankStatementLine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class UnmatchBankStatementLineCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _reconciliationId;
    private readonly Guid _matchedLineId;
    private readonly Guid _unmatchedLineId;

    public UnmatchBankStatementLineCommandHandlerTests()
    {
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);

        var entry = JournalEntry.Create(id => $"JE-{id:N}", january.Id, new DateOnly(2026, 1, 15));
        entry.AddLine(JournalEntryLine.Create(cash.Id, 500m, 0m, "USD", 1m, 500m, 0m));
        entry.AddLine(JournalEntryLine.Create(revenue.Id, 0m, 500m, "USD", 1m, 0m, 500m));
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);

        var deposit = BankTransaction.Create(id => $"BTX-{id:N}", bankAccount.Id, BankTransactionType.Deposit, 500m, new DateOnly(2026, 1, 15), revenue.Id, entry.Id);

        var reconciliation = BankReconciliation.Create(bankAccount.Id, new DateOnly(2026, 1, 31), 500m);
        var matchedLine = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), "Deposit", 500m, null);
        var unmatchedLine = reconciliation.AddStatementLine(new DateOnly(2026, 1, 16), "Fee", -25m, null);
        reconciliation.MatchLine(matchedLine.Id, [deposit.Id]);

        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, revenue);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.BankTransactions.Add(deposit);
        _fixture.DbContext.BankReconciliations.Add(reconciliation);
        _fixture.DbContext.SaveChanges();

        _reconciliationId = reconciliation.Id;
        _matchedLineId = matchedLine.Id;
        _unmatchedLineId = unmatchedLine.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private UnmatchBankStatementLineCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    [Fact]
    public async Task Handle_MatchedLine_ClearsTheMatch()
    {
        var result = await CreateHandler().Handle(new UnmatchBankStatementLineCommand(_reconciliationId, _matchedLineId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reconciliation = await _fixture.DbContext.BankReconciliations.Include(r => r.StatementLines).ThenInclude(l => l.Matches).FirstAsync(r => r.Id == _reconciliationId);
        Assert.Empty(reconciliation.StatementLines.Single(l => l.Id == _matchedLineId).Matches);
    }

    [Fact]
    public async Task Handle_AlreadyUnmatchedLine_Fails()
    {
        var result = await CreateHandler().Handle(new UnmatchBankStatementLineCommand(_reconciliationId, _unmatchedLineId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankStatementLine.InvalidTransition", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
