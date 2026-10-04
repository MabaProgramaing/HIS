using GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class GetBankReconciliationQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _cashGlAccountId;
    private readonly Guid _revenueId;
    private readonly Guid _expenseId;
    private readonly Guid _bankAccountId;

    public GetBankReconciliationQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var expense = Account.Create("5000", "Bank Fees", AccountType.Expense, isPostingAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(cash, revenue, expense);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _cashGlAccountId = cash.Id;
        _revenueId = revenue.Id;
        _expenseId = expense.Id;
        _bankAccountId = bankAccount.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private readonly FakeCurrentUserService _user = new();

    private GetBankReconciliationQueryHandler CreateHandler() => new(_fixture.DbContext, _user);

    private JournalEntry PostEntry(DateOnly entryDate, Action<JournalEntry> addLines)
    {
        var entry = JournalEntry.Create(id => $"JE-{id:N}", _januaryId, entryDate);
        addLines(entry);
        entry.SubmitForApproval();
        entry.Approve();
        entry.Post(DateTimeOffset.UtcNow);
        return entry;
    }

    private BankTransaction CreateTransaction(BankTransactionType type, decimal amount, DateOnly date, Guid counterpartyAccountId, Guid journalEntryId) =>
        BankTransaction.Create(id => $"BTX-{id:N}", _bankAccountId, type, amount, date, counterpartyAccountId, journalEntryId);

    [Fact]
    public async Task Handle_FullyMatchedWithOneOutstandingDeposit_AdjustedBankBalanceEqualsBookBalance()
    {
        var depositEntry = PostEntry(new DateOnly(2026, 1, 15), e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashGlAccountId, 5000m, 0m, "USD", 1m, 5000m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 5000m, "USD", 1m, 0m, 5000m));
        });
        var withdrawalEntry = PostEntry(new DateOnly(2026, 1, 16), e =>
        {
            e.AddLine(JournalEntryLine.Create(_expenseId, 200m, 0m, "USD", 1m, 200m, 0m));
            e.AddLine(JournalEntryLine.Create(_cashGlAccountId, 0m, 200m, "USD", 1m, 0m, 200m));
        });
        var outstandingDepositEntry = PostEntry(new DateOnly(2026, 1, 20), e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashGlAccountId, 300m, 0m, "USD", 1m, 300m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 300m, "USD", 1m, 0m, 300m));
        });
        _fixture.DbContext.JournalEntries.AddRange(depositEntry, withdrawalEntry, outstandingDepositEntry);
        await _fixture.DbContext.SaveChangesAsync();

        var matchedDeposit = CreateTransaction(BankTransactionType.Deposit, 5000m, new DateOnly(2026, 1, 15), _revenueId, depositEntry.Id);
        var matchedWithdrawal = CreateTransaction(BankTransactionType.Withdrawal, 200m, new DateOnly(2026, 1, 16), _expenseId, withdrawalEntry.Id);
        var outstandingDeposit = CreateTransaction(BankTransactionType.Deposit, 300m, new DateOnly(2026, 1, 20), _revenueId, outstandingDepositEntry.Id);
        _fixture.DbContext.BankTransactions.AddRange(matchedDeposit, matchedWithdrawal, outstandingDeposit);
        await _fixture.DbContext.SaveChangesAsync();

        // The real bank statement only shows the two cleared items -- the $300 deposit is still in transit.
        var reconciliation = BankReconciliation.Create(_bankAccountId, new DateOnly(2026, 1, 31), 4800m);
        var depositLine = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), "Deposit", 5000m, null);
        var withdrawalLine = reconciliation.AddStatementLine(new DateOnly(2026, 1, 16), "Fee", -200m, null);
        reconciliation.MatchLine(depositLine.Id, [matchedDeposit.Id]);
        reconciliation.MatchLine(withdrawalLine.Id, [matchedWithdrawal.Id]);
        _fixture.DbContext.BankReconciliations.Add(reconciliation);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetBankReconciliationQuery(reconciliation.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = result.Value;
        Assert.Equal(5100m, dto.BookBalance);
        Assert.Equal(4800m, dto.StatementEndingBalance);
        Assert.Equal(5100m, dto.AdjustedBankBalance);
        Assert.Equal(0m, dto.Difference);

        var unmatched = Assert.Single(dto.UnmatchedTransactions);
        Assert.Equal(outstandingDeposit.Id, unmatched.Id);
        Assert.Equal(300m, unmatched.Amount);

        Assert.Equal(2, dto.StatementLines.Count);
        Assert.All(dto.StatementLines, l => Assert.Single(l.Matches));
    }

    [Fact]
    public async Task Handle_StatementEndingBalanceWrong_SurfacesNonzeroDifference()
    {
        var depositEntry = PostEntry(new DateOnly(2026, 1, 15), e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashGlAccountId, 5000m, 0m, "USD", 1m, 5000m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 5000m, "USD", 1m, 0m, 5000m));
        });
        _fixture.DbContext.JournalEntries.Add(depositEntry);
        await _fixture.DbContext.SaveChangesAsync();

        var deposit = CreateTransaction(BankTransactionType.Deposit, 5000m, new DateOnly(2026, 1, 15), _revenueId, depositEntry.Id);
        _fixture.DbContext.BankTransactions.Add(deposit);
        await _fixture.DbContext.SaveChangesAsync();

        // Deliberately wrong ending balance -- the bank statement was mistyped as 4900 instead of 5000.
        var reconciliation = BankReconciliation.Create(_bankAccountId, new DateOnly(2026, 1, 31), 4900m);
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), "Deposit", 5000m, null);
        reconciliation.MatchLine(line.Id, [deposit.Id]);
        _fixture.DbContext.BankReconciliations.Add(reconciliation);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new GetBankReconciliationQuery(reconciliation.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(5000m, result.Value.BookBalance);
        Assert.Equal(4900m, result.Value.AdjustedBankBalance);
        Assert.Equal(-100m, result.Value.Difference);
    }

    [Fact]
    public async Task Handle_WithoutViewBankBalance_WithholdsBalancesButKeepsTransactionDetail()
    {
        var entry = PostEntry(new DateOnly(2026, 1, 15), e =>
        {
            e.AddLine(JournalEntryLine.Create(_cashGlAccountId, 5000m, 0m, "USD", 1m, 5000m, 0m));
            e.AddLine(JournalEntryLine.Create(_revenueId, 0m, 5000m, "USD", 1m, 0m, 5000m));
        });
        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();

        var deposit = CreateTransaction(BankTransactionType.Deposit, 5000m, new DateOnly(2026, 1, 15), _revenueId, entry.Id);
        _fixture.DbContext.BankTransactions.Add(deposit);
        await _fixture.DbContext.SaveChangesAsync();

        var reconciliation = BankReconciliation.Create(_bankAccountId, new DateOnly(2026, 1, 31), 5000m);
        var line = reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), "Deposit", 5000m, null);
        reconciliation.MatchLine(line.Id, [deposit.Id]);
        _fixture.DbContext.BankReconciliations.Add(reconciliation);
        await _fixture.DbContext.SaveChangesAsync();

        _user.GrantedPermissions = ["billing:bank-reconciliations:read"];

        var result = await CreateHandler().Handle(new GetBankReconciliationQuery(reconciliation.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.StatementEndingBalance);
        Assert.Null(result.Value.BookBalance);
        Assert.Null(result.Value.AdjustedBankBalance);
        Assert.Null(result.Value.Difference);
        // The reconciliation's shape (which transactions matched which lines) is not itself a balance.
        Assert.Single(result.Value.StatementLines);
        Assert.Equal(5000m, result.Value.StatementLines[0].Matches[0].Amount);
    }

    [Fact]
    public async Task Handle_NonExistentReconciliation_Fails()
    {
        var result = await CreateHandler().Handle(new GetBankReconciliationQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankReconciliation.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
