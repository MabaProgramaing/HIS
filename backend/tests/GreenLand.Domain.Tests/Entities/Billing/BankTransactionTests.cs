using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class BankTransactionTests
{
    private static BankTransaction CreateTransaction(BankTransactionType type = BankTransactionType.Deposit, decimal amount = 500m) =>
        BankTransaction.Create(
            id => $"BTX-{id:N}"[..8], Guid.NewGuid(), type, amount,
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void Create_ValidTransaction_SetsAllFields()
    {
        var bankAccountId = Guid.NewGuid();
        var counterpartyAccountId = Guid.NewGuid();
        var journalEntryId = Guid.NewGuid();
        var date = new DateOnly(2026, 3, 1);

        var transaction = BankTransaction.Create(
            id => $"BTX-{id:N}"[..8], bankAccountId, BankTransactionType.Withdrawal, 250m, date, counterpartyAccountId, journalEntryId, " Bank fee ");

        Assert.Equal(bankAccountId, transaction.BankAccountId);
        Assert.Equal(BankTransactionType.Withdrawal, transaction.Type);
        Assert.Equal(250m, transaction.Amount);
        Assert.Equal(date, transaction.TransactionDate);
        Assert.Equal(counterpartyAccountId, transaction.CounterpartyAccountId);
        Assert.Equal(journalEntryId, transaction.JournalEntryId);
        Assert.Equal("Bank fee", transaction.Description);
        Assert.False(string.IsNullOrWhiteSpace(transaction.Number));
    }

    [Fact]
    public void Create_ZeroAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateTransaction(amount: 0m));

    [Fact]
    public void Create_NegativeAmount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateTransaction(amount: -10m));

    [Fact]
    public void Create_EmptyBankAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => BankTransaction.Create(
            id => $"BTX-{id:N}"[..8], Guid.Empty, BankTransactionType.Deposit, 100m,
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void Create_EmptyCounterpartyAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => BankTransaction.Create(
            id => $"BTX-{id:N}"[..8], Guid.NewGuid(), BankTransactionType.Deposit, 100m,
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.Empty, Guid.NewGuid()));

    [Fact]
    public void Create_EmptyJournalEntryId_Throws() =>
        Assert.Throws<ArgumentException>(() => BankTransaction.Create(
            id => $"BTX-{id:N}"[..8], Guid.NewGuid(), BankTransactionType.Deposit, 100m,
            DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.Empty));
}
