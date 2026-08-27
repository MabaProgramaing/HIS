using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A physical cheque, incoming or outgoing (spec §33), drawn against or deposited into a
/// <see cref="BankAccount"/>. <see cref="JournalEntryId"/>'s presence marks whether this cheque has
/// reached the GL yet: an <see cref="ChequeDirection.Outgoing"/> cheque posts immediately at
/// <see cref="CreateOutgoing"/> (writing and handing over a cheque is itself the payment event, the
/// same reasoning <see cref="BankTransaction"/>'s Withdrawal follows), while an
/// <see cref="ChequeDirection.Incoming"/> one starts unposted (<see cref="CreateIncoming"/>) and only
/// reaches the GL once <see cref="Deposit"/>ed -- a cheque sitting in a drawer isn't income yet, the
/// same deferred-posting shape <c>PettyCashTransaction</c>'s Expense already established.
/// <see cref="ReversalJournalEntryId"/> is set by <see cref="Bounce"/> or a <see cref="Cancel"/> that
/// had already posted, mirroring how <c>CustomerPayment</c>'s own Cancel reverses its Journal Entry.</summary>
public sealed class Cheque : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public string ChequeNumber { get; private set; } = null!;

    public ChequeDirection Direction { get; private set; }

    public Guid BankAccountId { get; private set; }

    public string CounterpartyName { get; private set; } = null!;

    public decimal Amount { get; private set; }

    public DateOnly IssueDate { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public Guid OffsetAccountId { get; private set; }

    public string? Description { get; private set; }

    public ChequeStatus Status { get; private set; }

    public Guid? JournalEntryId { get; private set; }

    public Guid? ReversalJournalEntryId { get; private set; }

    private Cheque()
    {
    }

    public static Cheque CreateOutgoing(
        Func<Guid, string> numberFactory,
        string chequeNumber,
        Guid bankAccountId,
        string payeeName,
        decimal amount,
        DateOnly issueDate,
        DateOnly? dueDate,
        Guid offsetAccountId,
        Guid journalEntryId,
        string? description = null)
    {
        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required for an outgoing cheque.", nameof(journalEntryId));

        var cheque = Create(numberFactory, chequeNumber, ChequeDirection.Outgoing, bankAccountId, payeeName, amount, issueDate, dueDate, offsetAccountId, description);
        cheque.JournalEntryId = journalEntryId;
        return cheque;
    }

    public static Cheque CreateIncoming(
        Func<Guid, string> numberFactory,
        string chequeNumber,
        Guid bankAccountId,
        string payerName,
        decimal amount,
        DateOnly receivedDate,
        DateOnly? dueDate,
        Guid offsetAccountId,
        string? description = null) =>
        Create(numberFactory, chequeNumber, ChequeDirection.Incoming, bankAccountId, payerName, amount, receivedDate, dueDate, offsetAccountId, description);

    private static Cheque Create(
        Func<Guid, string> numberFactory,
        string chequeNumber,
        ChequeDirection direction,
        Guid bankAccountId,
        string counterpartyName,
        decimal amount,
        DateOnly issueDate,
        DateOnly? dueDate,
        Guid offsetAccountId,
        string? description)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (string.IsNullOrWhiteSpace(chequeNumber))
            throw new ArgumentException("Cheque number is required.", nameof(chequeNumber));

        if (bankAccountId == Guid.Empty)
            throw new ArgumentException("Bank account is required.", nameof(bankAccountId));

        if (string.IsNullOrWhiteSpace(counterpartyName))
            throw new ArgumentException("Counterparty name is required.", nameof(counterpartyName));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Cheque amount must be positive.");

        if (offsetAccountId == Guid.Empty)
            throw new ArgumentException("Offset account is required.", nameof(offsetAccountId));

        if (dueDate is not null && dueDate < issueDate)
            throw new ArgumentException("Due date cannot be before the issue date.", nameof(dueDate));

        var cheque = new Cheque
        {
            ChequeNumber = chequeNumber.Trim(),
            Direction = direction,
            BankAccountId = bankAccountId,
            CounterpartyName = counterpartyName.Trim(),
            Amount = amount,
            IssueDate = issueDate,
            DueDate = dueDate,
            OffsetAccountId = offsetAccountId,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Status = ChequeStatus.Recorded
        };

        var number = numberFactory(cheque.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Cheque reference number is required.", nameof(numberFactory));

        cheque.Number = number.Trim();

        return cheque;
    }

    public void Deposit(Guid journalEntryId)
    {
        if (Direction != ChequeDirection.Incoming)
            throw new InvalidOperationException("Only an incoming cheque can be deposited.");

        if (Status != ChequeStatus.Recorded)
            throw new InvalidOperationException($"Cannot deposit a cheque in {Status} status.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        JournalEntryId = journalEntryId;
        Status = ChequeStatus.Deposited;
    }

    public void Clear()
    {
        if (JournalEntryId is null)
            throw new InvalidOperationException("Cannot clear a cheque that has not been posted yet.");

        if (Status is not (ChequeStatus.Recorded or ChequeStatus.Deposited))
            throw new InvalidOperationException($"Cannot clear a cheque in {Status} status.");

        Status = ChequeStatus.Cleared;
    }

    /// <summary>The cheque failed at the bank after it had already been posted -- insufficient funds
    /// on an Outgoing cheque, or a deposited Incoming one returned unpaid. Requires the reversing
    /// Journal Entry the application layer already built and posted.</summary>
    public void Bounce(Guid reversalJournalEntryId)
    {
        if (JournalEntryId is null)
            throw new InvalidOperationException("Cannot bounce a cheque that has not been posted yet.");

        if (Status is not (ChequeStatus.Recorded or ChequeStatus.Deposited))
            throw new InvalidOperationException($"Cannot bounce a cheque in {Status} status.");

        if (reversalJournalEntryId == Guid.Empty)
            throw new ArgumentException("Reversal journal entry is required.", nameof(reversalJournalEntryId));

        Status = ChequeStatus.Bounced;
        ReversalJournalEntryId = reversalJournalEntryId;
    }

    /// <summary>Voids the cheque before it clears -- a reversal entry is required only if this cheque
    /// had already posted (an Outgoing cheque, always; an Incoming one, never, since it's only ever
    /// cancellable from <see cref="ChequeStatus.Recorded"/> before <see cref="Deposit"/>).</summary>
    public void Cancel(Guid? reversalJournalEntryId)
    {
        if (Status != ChequeStatus.Recorded)
            throw new InvalidOperationException($"Cannot cancel a cheque in {Status} status.");

        if (JournalEntryId is not null && reversalJournalEntryId is null)
            throw new ArgumentException("A reversal journal entry is required to cancel a posted cheque.", nameof(reversalJournalEntryId));

        if (JournalEntryId is null && reversalJournalEntryId is not null)
            throw new ArgumentException("This cheque was never posted -- there is nothing to reverse.", nameof(reversalJournalEntryId));

        Status = ChequeStatus.Cancelled;
        ReversalJournalEntryId = reversalJournalEntryId;
    }
}
