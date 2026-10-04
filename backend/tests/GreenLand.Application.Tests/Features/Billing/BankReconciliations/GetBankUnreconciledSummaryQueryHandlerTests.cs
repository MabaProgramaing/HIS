using GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankUnreconciledSummary;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class GetBankUnreconciledSummaryQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _bankAccountId;
    private readonly Guid _matchedDepositId;
    private readonly Guid _unmatchedDepositId;
    private readonly Guid _unmatchedWithdrawalId;

    public GetBankUnreconciledSummaryQueryHandlerTests()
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

        var matchedDeposit = BankTransaction.Create(id => $"BTX-{id:N}", bankAccount.Id, BankTransactionType.Deposit, 500m, new DateOnly(2026, 1, 15), revenue.Id, entry.Id);
        var unmatchedDeposit = BankTransaction.Create(id => $"BTX-{id:N}", bankAccount.Id, BankTransactionType.Deposit, 300m, new DateOnly(2026, 1, 20), revenue.Id, entry.Id);
        var unmatchedWithdrawal = BankTransaction.Create(id => $"BTX-{id:N}", bankAccount.Id, BankTransactionType.Withdrawal, 100m, new DateOnly(2026, 1, 22), revenue.Id, entry.Id);

        var reconciliation = BankReconciliation.Create(bankAccount.Id, new DateOnly(2026, 1, 31), 500m);
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), "Deposit", 500m, null);
        reconciliation.MatchLine(line.Id, [matchedDeposit.Id]);

        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, revenue);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.JournalEntries.Add(entry);
        _fixture.DbContext.BankTransactions.AddRange(matchedDeposit, unmatchedDeposit, unmatchedWithdrawal);
        _fixture.DbContext.BankReconciliations.Add(reconciliation);
        _fixture.DbContext.BankStatementLineMatches.AddRange(line.Matches);
        _fixture.DbContext.SaveChanges();

        _bankAccountId = bankAccount.Id;
        _matchedDepositId = matchedDeposit.Id;
        _unmatchedDepositId = unmatchedDeposit.Id;
        _unmatchedWithdrawalId = unmatchedWithdrawal.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private readonly FakeCurrentUserService _user = new();

    private GetBankUnreconciledSummaryQueryHandler CreateHandler() => new(_fixture.DbContext, _user);

    [Fact]
    public async Task Handle_OnlyCountsTransactionsNeverMatchedToAnyStatementLine()
    {
        var result = await CreateHandler().Handle(new GetBankUnreconciledSummaryQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var account = Assert.Single(result.Value.Accounts);
        Assert.Equal(_bankAccountId, account.BankAccountId);
        Assert.Equal(2, account.UnmatchedTransactionCount); // the matched deposit is excluded
        Assert.Equal(200m, account.UnmatchedAmount); // +300 deposit, -100 withdrawal
        Assert.Equal(2, result.Value.TotalUnmatchedTransactionCount);
        Assert.Equal(200m, result.Value.TotalUnmatchedAmount);
    }

    [Fact]
    public async Task Handle_WithoutViewBankBalance_WithholdsAmountsButKeepsCounts()
    {
        _user.GrantedPermissions = ["billing:bank-reconciliations:read"];

        var result = await CreateHandler().Handle(new GetBankUnreconciledSummaryQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var account = Assert.Single(result.Value.Accounts);
        Assert.Equal(2, account.UnmatchedTransactionCount);
        Assert.Null(account.UnmatchedAmount);
        Assert.Equal(2, result.Value.TotalUnmatchedTransactionCount);
        Assert.Null(result.Value.TotalUnmatchedAmount);
    }

    public void Dispose() => _fixture.Dispose();
}
