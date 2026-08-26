using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A posted movement against one <see cref="PettyCashFund"/> (spec §29). <see cref="ExpenseAccountId"/>
/// is set only for <see cref="PettyCashTransactionType.Expense"/> (the GL expense account this voucher
/// will eventually be charged to at replenishment time); <see cref="CounterpartyAccountId"/> and
/// <see cref="JournalEntryId"/> are set for every other type (the Bank/Cash account the fund was
/// topped up from or settled back into, and the entry that posted it) -- an Expense has neither,
/// since it doesn't post to the GL until reimbursed. <see cref="ReplenishmentTransactionId"/> is set
/// only once an Expense has been reimbursed, linking it to the specific
/// <see cref="PettyCashTransactionType.Replenishment"/> row that did it -- null means still
/// outstanding (spent but not yet reimbursed).</summary>
public sealed class PettyCashTransaction : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid FundId { get; private set; }

    public PettyCashTransactionType Type { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly TransactionDate { get; private set; }

    public string? Description { get; private set; }

    public Guid? ExpenseAccountId { get; private set; }

    public Guid? CounterpartyAccountId { get; private set; }

    public Guid? JournalEntryId { get; private set; }

    public Guid? ReplenishmentTransactionId { get; private set; }

    private PettyCashTransaction()
    {
    }

    public static PettyCashTransaction CreateExpense(
        Func<Guid, string> numberFactory, Guid fundId, decimal amount, DateOnly transactionDate, Guid expenseAccountId, string? description = null)
    {
        if (expenseAccountId == Guid.Empty)
            throw new ArgumentException("Expense account is required.", nameof(expenseAccountId));

        var transaction = Create(numberFactory, fundId, PettyCashTransactionType.Expense, amount, transactionDate, description);
        transaction.ExpenseAccountId = expenseAccountId;
        return transaction;
    }

    public static PettyCashTransaction CreatePosted(
        Func<Guid, string> numberFactory,
        Guid fundId,
        PettyCashTransactionType type,
        decimal amount,
        DateOnly transactionDate,
        Guid counterpartyAccountId,
        Guid journalEntryId,
        string? description = null)
    {
        if (type == PettyCashTransactionType.Expense)
            throw new ArgumentException("Use CreateExpense for an Expense transaction.", nameof(type));

        if (counterpartyAccountId == Guid.Empty)
            throw new ArgumentException("Counterparty account is required.", nameof(counterpartyAccountId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        var transaction = Create(numberFactory, fundId, type, amount, transactionDate, description);
        transaction.CounterpartyAccountId = counterpartyAccountId;
        transaction.JournalEntryId = journalEntryId;
        return transaction;
    }

    private static PettyCashTransaction Create(
        Func<Guid, string> numberFactory, Guid fundId, PettyCashTransactionType type, decimal amount, DateOnly transactionDate, string? description)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (fundId == Guid.Empty)
            throw new ArgumentException("Fund is required.", nameof(fundId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Transaction amount must be positive.");

        var transaction = new PettyCashTransaction
        {
            FundId = fundId,
            Type = type,
            Amount = amount,
            TransactionDate = transactionDate,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };

        var number = numberFactory(transaction.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Transaction number is required.", nameof(numberFactory));

        transaction.Number = number.Trim();

        return transaction;
    }

    public void MarkReplenished(Guid replenishmentTransactionId)
    {
        if (Type != PettyCashTransactionType.Expense)
            throw new InvalidOperationException("Only an Expense transaction can be reimbursed.");

        if (ReplenishmentTransactionId is not null)
            throw new InvalidOperationException("This expense has already been reimbursed.");

        if (replenishmentTransactionId == Guid.Empty)
            throw new ArgumentException("Replenishment transaction is required.", nameof(replenishmentTransactionId));

        ReplenishmentTransactionId = replenishmentTransactionId;
    }
}
