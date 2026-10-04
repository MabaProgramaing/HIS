using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Recognizes an Expense or Revenue amount before the real invoice arrives (spec §118) --
/// the accrual itself IS the posting event (the same immediate-post shape <c>RunDepreciation</c>
/// already uses for its own system-generated entries), recorded against a caller-chosen accrual
/// account (an "Accrued Expenses Payable" liability for an <see cref="AccrualType.ExpenseAccrual"/>,
/// an "Accrued Revenue Receivable" asset for a <see cref="AccrualType.RevenueAccrual"/>) rather than
/// a hardcoded one, the same "caller picks the GL account" convention every other posting command in
/// this codebase already follows. Reversing it (once the real invoice actually arrives) reuses
/// <see cref="JournalEntry.CreateReversal"/> directly -- there is no separate "unwind" journal-entry
/// shape to invent, since an accrual reversed is just its own posted entry with debit/credit
/// swapped, exactly what that method already builds.</summary>
public sealed class Accrual : AuditableEntity
{
    /// <summary>The group company this accrual belongs to (spec §47); null in a single-company setup. Set when it is recorded; its entry and reversal post to this company's books.</summary>
    public Guid? CompanyId { get; private set; }

    public string Number { get; private set; } = null!;

    public AccrualType Type { get; private set; }

    public Guid AccrualAccountId { get; private set; }

    public Guid RecognitionAccountId { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly EntryDate { get; private set; }

    public string? Description { get; private set; }

    public AccrualStatus Status { get; private set; }

    public Guid JournalEntryId { get; private set; }

    public Guid? ReversalJournalEntryId { get; private set; }

    private Accrual()
    {
    }

    public static Accrual Create(
        Func<Guid, string> numberFactory,
        AccrualType type,
        Guid accrualAccountId,
        Guid recognitionAccountId,
        decimal amount,
        DateOnly entryDate,
        string? description,
        Guid journalEntryId)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (accrualAccountId == Guid.Empty)
            throw new ArgumentException("Accrual account is required.", nameof(accrualAccountId));

        if (recognitionAccountId == Guid.Empty)
            throw new ArgumentException("Recognition account is required.", nameof(recognitionAccountId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Accrual amount must be positive.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        var accrual = new Accrual
        {
            Type = type,
            AccrualAccountId = accrualAccountId,
            RecognitionAccountId = recognitionAccountId,
            Amount = amount,
            EntryDate = entryDate,
            Description = description?.Trim(),
            Status = AccrualStatus.Posted,
            JournalEntryId = journalEntryId
        };

        var number = numberFactory(accrual.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Accrual number is required.", nameof(numberFactory));

        accrual.Number = number.Trim();

        return accrual;
    }

    public void MarkReversed(Guid reversalJournalEntryId)
    {
        if (Status != AccrualStatus.Posted)
            throw new InvalidOperationException($"Cannot reverse an accrual in {Status} status.");

        if (reversalJournalEntryId == Guid.Empty)
            throw new ArgumentException("Reversal journal entry is required.", nameof(reversalJournalEntryId));

        Status = AccrualStatus.Reversed;
        ReversalJournalEntryId = reversalJournalEntryId;
    }

    /// <summary>Which group company the accrual belongs to, or none.</summary>
    public void AssignCompany(Guid? companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        CompanyId = companyId;
    }
}
