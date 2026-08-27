using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class PettyCashTransactionTests
{
    [Fact]
    public void CreateExpense_ValidTransaction_SetsExpenseAccountAndLeavesOthersNull()
    {
        var fundId = Guid.NewGuid();
        var expenseAccountId = Guid.NewGuid();

        var transaction = PettyCashTransaction.CreateExpense(
            id => $"PCX-{id:N}"[..8], fundId, 25m, new DateOnly(2026, 1, 10), expenseAccountId, " Taxi fare ");

        Assert.Equal(fundId, transaction.FundId);
        Assert.Equal(PettyCashTransactionType.Expense, transaction.Type);
        Assert.Equal(25m, transaction.Amount);
        Assert.Equal(expenseAccountId, transaction.ExpenseAccountId);
        Assert.Null(transaction.CounterpartyAccountId);
        Assert.Null(transaction.JournalEntryId);
        Assert.Null(transaction.ReplenishmentTransactionId);
        Assert.Equal("Taxi fare", transaction.Description);
    }

    [Fact]
    public void CreateExpense_EmptyExpenseAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => PettyCashTransaction.CreateExpense(
            id => $"PCX-{id:N}"[..8], Guid.NewGuid(), 25m, new DateOnly(2026, 1, 10), Guid.Empty));

    [Fact]
    public void CreateExpense_ZeroAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PettyCashTransaction.CreateExpense(
            id => $"PCX-{id:N}"[..8], Guid.NewGuid(), 0m, new DateOnly(2026, 1, 10), Guid.NewGuid()));

    [Fact]
    public void CreatePosted_ValidFunding_SetsCounterpartyAndJournalEntryAndLeavesExpenseAccountNull()
    {
        var fundId = Guid.NewGuid();
        var counterpartyId = Guid.NewGuid();
        var journalEntryId = Guid.NewGuid();

        var transaction = PettyCashTransaction.CreatePosted(
            id => $"PCF-{id:N}"[..8], fundId, PettyCashTransactionType.Funding, 500m, new DateOnly(2026, 1, 5), counterpartyId, journalEntryId);

        Assert.Equal(PettyCashTransactionType.Funding, transaction.Type);
        Assert.Equal(counterpartyId, transaction.CounterpartyAccountId);
        Assert.Equal(journalEntryId, transaction.JournalEntryId);
        Assert.Null(transaction.ExpenseAccountId);
    }

    [Fact]
    public void CreatePosted_ExpenseType_Throws() =>
        Assert.Throws<ArgumentException>(() => PettyCashTransaction.CreatePosted(
            id => $"PCF-{id:N}"[..8], Guid.NewGuid(), PettyCashTransactionType.Expense, 500m, new DateOnly(2026, 1, 5), Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void CreatePosted_EmptyCounterpartyAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => PettyCashTransaction.CreatePosted(
            id => $"PCF-{id:N}"[..8], Guid.NewGuid(), PettyCashTransactionType.Funding, 500m, new DateOnly(2026, 1, 5), Guid.Empty, Guid.NewGuid()));

    [Fact]
    public void CreatePosted_EmptyJournalEntryId_Throws() =>
        Assert.Throws<ArgumentException>(() => PettyCashTransaction.CreatePosted(
            id => $"PCF-{id:N}"[..8], Guid.NewGuid(), PettyCashTransactionType.Funding, 500m, new DateOnly(2026, 1, 5), Guid.NewGuid(), Guid.Empty));

    [Fact]
    public void MarkReplenished_OutstandingExpense_SetsReplenishmentTransactionId()
    {
        var expense = PettyCashTransaction.CreateExpense(id => $"PCX-{id:N}"[..8], Guid.NewGuid(), 25m, new DateOnly(2026, 1, 10), Guid.NewGuid());
        var replenishmentId = Guid.NewGuid();

        expense.MarkReplenished(replenishmentId);

        Assert.Equal(replenishmentId, expense.ReplenishmentTransactionId);
    }

    [Fact]
    public void MarkReplenished_AlreadyReplenishedExpense_Throws()
    {
        var expense = PettyCashTransaction.CreateExpense(id => $"PCX-{id:N}"[..8], Guid.NewGuid(), 25m, new DateOnly(2026, 1, 10), Guid.NewGuid());
        expense.MarkReplenished(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => expense.MarkReplenished(Guid.NewGuid()));
    }

    [Fact]
    public void MarkReplenished_OnFundingTransaction_Throws()
    {
        var funding = PettyCashTransaction.CreatePosted(
            id => $"PCF-{id:N}"[..8], Guid.NewGuid(), PettyCashTransactionType.Funding, 500m, new DateOnly(2026, 1, 5), Guid.NewGuid(), Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => funding.MarkReplenished(Guid.NewGuid()));
    }
}
