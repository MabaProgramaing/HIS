using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A posted movement against one <see cref="BankAccount"/> (spec §30-31 Cash/Bank
/// Management) -- Deposit, Withdrawal, or one side of a Transfer. Recording one is itself the
/// source event (like a customer payment), so the application layer builds and posts the
/// <see cref="JournalEntry"/> in the same handler that creates this record; there is no separate
/// draft/post step and, for now, no cancellation (the Payment engine's Cancel is a natural
/// follow-up once a real need for it shows up here). <see cref="CounterpartyAccountId"/> is the
/// other GL account the entry touched -- the offset account for a Deposit/Withdrawal, or the other
/// bank account's own GL account for a Transfer -- kept for display, since the entry itself already
/// has the authoritative lines.</summary>
public sealed class BankTransaction : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid BankAccountId { get; private set; }

    public BankTransactionType Type { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly TransactionDate { get; private set; }

    public string? Description { get; private set; }

    public Guid CounterpartyAccountId { get; private set; }

    public Guid JournalEntryId { get; private set; }

    private BankTransaction()
    {
    }

    public static BankTransaction Create(
        Func<Guid, string> numberFactory,
        Guid bankAccountId,
        BankTransactionType type,
        decimal amount,
        DateOnly transactionDate,
        Guid counterpartyAccountId,
        Guid journalEntryId,
        string? description = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (bankAccountId == Guid.Empty)
            throw new ArgumentException("Bank account is required.", nameof(bankAccountId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Transaction amount must be positive.");

        if (counterpartyAccountId == Guid.Empty)
            throw new ArgumentException("Counterparty account is required.", nameof(counterpartyAccountId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        var transaction = new BankTransaction
        {
            BankAccountId = bankAccountId,
            Type = type,
            Amount = amount,
            TransactionDate = transactionDate,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            CounterpartyAccountId = counterpartyAccountId,
            JournalEntryId = journalEntryId
        };

        var number = numberFactory(transaction.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Transaction number is required.", nameof(numberFactory));

        transaction.Number = number.Trim();

        return transaction;
    }
}
