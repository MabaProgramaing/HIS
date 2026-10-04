using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Aggregate root of the General Ledger (spec §2-3). Enforces the two rules that make it a
/// real ledger rather than a list of transactions: lines must balance in base currency before Posting
/// (spec §1), and once Posted the entry is immutable -- any correction is a new entry created via
/// <see cref="CreateReversal"/>, never an edit of this one (spec §157-158).</summary>
public sealed class JournalEntry : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly EntryDate { get; private set; }

    public string? Description { get; private set; }

    public JournalEntryStatus Status { get; private set; }

    /// <summary>What business document/process produced this entry (e.g. "SalesInvoice", "PayrollRun"),
    /// paired with <see cref="SourceId"/> for traceability from GL back to the source (spec §87).</summary>
    public string? SourceType { get; private set; }

    public Guid? SourceId { get; private set; }

    /// <summary>
    /// The AppUser who drafted this entry, if known — the maker half of maker-checker (HIS-157).
    ///
    /// <para>
    /// <b>Why a typed id and not <c>AuditableEntity.CreatedBy</c>, which already exists.</b> The audit
    /// interceptor sets <c>CreatedBy</c> to <c>currentUser.Username</c> — a <b>mutable display
    /// string</b>. A control that refuses "the same person" by comparing usernames stops working the
    /// moment someone is renamed, and it fails <em>open</em>: the drafter would simply be allowed to
    /// approve. So this is the user id, the same choice <c>PayrollRun.CreatedByUserId</c> made.
    /// </para>
    ///
    /// <para>
    /// Null for entries drafted before HIS-157 and for system-derived ones (a reversal, which never
    /// went through a fresh human decision). Every check reads <c>is not null &amp;&amp;</c>, so a null
    /// drafter is not a refusal — an entry nobody can be shown to have drafted is not evidence that
    /// this approver drafted it.
    /// </para>
    /// </summary>
    public Guid? CreatedByUserId { get; private set; }

    /// <summary>Set on the reversing entry, pointing back at the entry it reverses (spec §158).</summary>
    public Guid? ReversalOfJournalEntryId { get; private set; }

    /// <summary>Set on the original entry once a reversal has been posted against it (spec §158).</summary>
    public Guid? ReversedByJournalEntryId { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    private readonly List<JournalEntryLine> _lines = [];

    public IReadOnlyCollection<JournalEntryLine> Lines => _lines.AsReadOnly();

    private JournalEntry()
    {
    }

    public static JournalEntry Create(
        Func<Guid, string> numberFactory,
        Guid fiscalPeriodId,
        DateOnly entryDate,
        string? description = null,
        string? sourceType = null,
        Guid? sourceId = null,
        Guid? createdByUserId = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        var entry = new JournalEntry
        {
            FiscalPeriodId = fiscalPeriodId,
            EntryDate = entryDate,
            Description = description?.Trim(),
            SourceType = sourceType?.Trim(),
            SourceId = sourceId,
            CreatedByUserId = createdByUserId,
            Status = JournalEntryStatus.Draft
        };

        var number = numberFactory(entry.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Journal entry number is required.", nameof(numberFactory));

        entry.Number = number.Trim();

        return entry;
    }

    public void AddLine(JournalEntryLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (Status != JournalEntryStatus.Draft)
            throw new InvalidOperationException($"Lines can only be added while the journal entry is in Draft status (current: {Status}).");

        line.AssignToJournalEntry(Id);
        _lines.Add(line);
    }

    public void SubmitForApproval()
    {
        if (Status != JournalEntryStatus.Draft)
            throw new InvalidOperationException($"Cannot submit a journal entry in {Status} status.");

        EnsureBalanced();

        Status = JournalEntryStatus.PendingApproval;
    }

    public void Approve()
    {
        if (Status != JournalEntryStatus.PendingApproval)
            throw new InvalidOperationException($"Cannot approve a journal entry in {Status} status.");

        EnsureBalanced();

        Status = JournalEntryStatus.Approved;
    }

    /// <summary>The hard gate spec §1 requires: an unbalanced entry can never reach Posted, regardless
    /// of what happened (or was skipped) earlier in its lifecycle.</summary>
    public void Post(DateTimeOffset postedAt)
    {
        if (Status != JournalEntryStatus.Approved)
            throw new InvalidOperationException($"Cannot post a journal entry in {Status} status.");

        EnsureBalanced();

        Status = JournalEntryStatus.Posted;
        PostedAt = postedAt;
    }

    public void Cancel()
    {
        if (Status is not (JournalEntryStatus.Draft or JournalEntryStatus.PendingApproval))
            throw new InvalidOperationException(
                $"Cannot cancel a journal entry in {Status} status -- a Posted entry must be reversed, not cancelled.");

        Status = JournalEntryStatus.Cancelled;
    }

    /// <summary>Marks this entry as superseded by a reversal. The reversal itself is created via
    /// <see cref="CreateReversal"/> and posted independently; this only records the link once that
    /// reversal exists, so the original's financial data is never touched (spec §157-158).</summary>
    public void MarkReversed(Guid reversingJournalEntryId)
    {
        if (Status != JournalEntryStatus.Posted)
            throw new InvalidOperationException($"Cannot reverse a journal entry in {Status} status.");

        Status = JournalEntryStatus.Reversed;
        ReversedByJournalEntryId = reversingJournalEntryId;
    }

    /// <summary>Builds the reversing entry for an original Posted entry: same lines with debit/credit
    /// swapped, so posting it drives the reversed accounts back to zero net effect (spec §158). Every dimension is
    /// carried over too -- a reversal that dropped them would leave the original's company, branch or project
    /// figures standing after the entry itself was undone.</summary>
    public static JournalEntry CreateReversal(
        JournalEntry original,
        Func<Guid, string> numberFactory,
        Guid fiscalPeriodId,
        DateOnly entryDate,
        string? description = null)
    {
        ArgumentNullException.ThrowIfNull(original);

        if (original.Status != JournalEntryStatus.Posted)
            throw new InvalidOperationException($"Cannot reverse a journal entry in {original.Status} status.");

        var reversal = Create(
            numberFactory,
            fiscalPeriodId,
            entryDate,
            description ?? $"Reversal of {original.Number}",
            original.SourceType,
            original.SourceId);

        reversal.ReversalOfJournalEntryId = original.Id;

        foreach (var line in original.Lines)
        {
            reversal.AddLine(JournalEntryLine.Create(
                line.AccountId,
                debitAmount: line.CreditAmount,
                creditAmount: line.DebitAmount,
                line.CurrencyCode,
                line.ExchangeRate,
                baseCurrencyDebitAmount: line.BaseCurrencyCreditAmount,
                baseCurrencyCreditAmount: line.BaseCurrencyDebitAmount,
                line.Description,
                line.CostCenterId,
                line.ProfitCenterId,
                line.CompanyId,
                line.BranchId,
                line.DepartmentId,
                line.ProjectId,
                line.BusinessUnitId,
                line.EmployeeId,
                line.SalesChannelId,
                line.RegionId,
                line.ContractId,
                line.CustomDimensionId,
                line.IntercompanyPartnerId));
        }

        return reversal;
    }

    private void EnsureBalanced()
    {
        if (_lines.Count == 0)
            throw new InvalidOperationException("A journal entry must have at least one line.");

        var totalDebit = _lines.Sum(l => l.BaseCurrencyDebitAmount);
        var totalCredit = _lines.Sum(l => l.BaseCurrencyCreditAmount);

        if (totalDebit != totalCredit)
            throw new InvalidOperationException(
                $"Journal entry is not balanced: total debit {totalDebit} does not equal total credit {totalCredit}.");
    }
}
