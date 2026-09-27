using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One line of a recurring invoice, as keyed: priced again on each occurrence like any new invoice line.</summary>
public sealed record RecurringSalesInvoiceLineDraft(
    Guid? ItemId,
    string? Description,
    decimal Quantity,
    decimal UnitPrice,
    InvoiceDiscountType? DiscountType = null,
    decimal DiscountValue = 0m,
    Guid? RevenueAccountId = null,
    Guid? TaxCodeId = null,
    Guid? TaxGroupId = null);

/// <summary>
/// A sales invoice raised on a schedule (spec §82 recurring transactions): a service contract, a rental, a monthly
/// subscription. Each occurrence drafts a real <see cref="SalesInvoice"/> through the same pricing, tax and discount rules
/// as one keyed by hand -- and posts it when <see cref="AutoPost"/> is set -- exactly once per occurrence (spec §164; see
/// <see cref="RecurringSalesInvoiceRun"/>). The schedule behaves like a recurring journal's.
/// </summary>
public sealed class RecurringSalesInvoice : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    /// <summary>Carried onto each generated invoice.</summary>
    public string? Description { get; private set; }

    /// <summary>The invoices' currency; null bills in the base currency.</summary>
    public string? CurrencyCode { get; private set; }

    public Guid? CompanyId { get; private set; }

    public RecurrenceFrequency Frequency { get; private set; }

    public int IntervalCount { get; private set; } = 1;

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public int? MaxOccurrences { get; private set; }

    public int OccurrencesGenerated { get; private set; }

    public DateOnly? NextRunDate { get; private set; }

    public DateOnly? LastRunDate { get; private set; }

    public bool AutoPost { get; private set; }

    public RecurringJournalStatus Status { get; private set; }

    private readonly List<RecurringSalesInvoiceLine> _lines = [];

    public IReadOnlyCollection<RecurringSalesInvoiceLine> Lines => _lines.AsReadOnly();

    private RecurringSalesInvoice()
    {
    }

    public static RecurringSalesInvoice Create(
        string code, string name, Guid customerId, string? description, IReadOnlyList<RecurringSalesInvoiceLineDraft> lines,
        RecurrenceFrequency frequency, int intervalCount, DateOnly startDate, DateOnly? endDate = null, int? maxOccurrences = null,
        bool autoPost = false, string? currencyCode = null, Guid? companyId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        var invoice = new RecurringSalesInvoice
        {
            Code = code.Trim().ToUpperInvariant(),
            CustomerId = customerId,
            CurrencyCode = string.IsNullOrWhiteSpace(currencyCode) ? null : currencyCode.Trim().ToUpperInvariant(),
            CompanyId = companyId,
            Status = RecurringJournalStatus.Active,
        };

        invoice.Revise(name, description, lines, frequency, intervalCount, startDate, endDate, maxOccurrences, autoPost);
        return invoice;
    }

    /// <summary>Rewrites the lines and the schedule. Invoices already generated keep what they were raised with, and the
    /// schedule never goes back over an occurrence already generated.</summary>
    public void Revise(
        string name, string? description, IReadOnlyList<RecurringSalesInvoiceLineDraft> lines,
        RecurrenceFrequency frequency, int intervalCount, DateOnly startDate, DateOnly? endDate, int? maxOccurrences, bool autoPost)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required.", nameof(name));

        ArgumentNullException.ThrowIfNull(lines);

        if (lines.Count == 0)
            throw new ArgumentException("A recurring invoice needs at least one line.", nameof(lines));

        if (!Enum.IsDefined(frequency))
            throw new ArgumentException("Frequency must be a recognized value.", nameof(frequency));

        if (intervalCount < 1)
            throw new ArgumentOutOfRangeException(nameof(intervalCount), "The interval must be at least 1.");

        if (endDate < startDate)
            throw new ArgumentException("The end date cannot be before the start date.", nameof(endDate));

        if (maxOccurrences is < 1)
            throw new ArgumentOutOfRangeException(nameof(maxOccurrences), "The occurrence limit must be at least 1.");

        var replacement = lines.Select((l, i) => RecurringSalesInvoiceLine.Create(Id, i + 1, l)).ToList();

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        // Line n keeps its row and takes the new figures, so (recurring invoice, line number) never briefly exists twice.
        _lines.Sort((a, b) => a.LineNumber.CompareTo(b.LineNumber));

        for (var i = 0; i < replacement.Count; i++)
        {
            if (i < _lines.Count)
                _lines[i].CopyFrom(replacement[i]);
            else
                _lines.Add(replacement[i]);
        }

        if (_lines.Count > replacement.Count)
            _lines.RemoveRange(replacement.Count, _lines.Count - replacement.Count);

        Frequency = frequency;
        IntervalCount = intervalCount;
        StartDate = startDate;
        EndDate = endDate;
        MaxOccurrences = maxOccurrences;
        AutoPost = autoPost;

        var next = startDate;
        while (LastRunDate is { } last && next <= last)
            next = Advance(next);

        NextRunDate = next;

        if (Status == RecurringJournalStatus.Completed)
            Status = RecurringJournalStatus.Active;

        CompleteIfExhausted();
    }

    public void Pause()
    {
        if (Status != RecurringJournalStatus.Active)
            throw new InvalidOperationException($"Cannot pause a {Status} recurring invoice.");

        Status = RecurringJournalStatus.Paused;
    }

    public void Resume()
    {
        if (Status != RecurringJournalStatus.Paused)
            throw new InvalidOperationException($"Cannot resume a {Status} recurring invoice.");

        Status = RecurringJournalStatus.Active;
        CompleteIfExhausted();
    }

    public bool IsDue(DateOnly asOf) => Status == RecurringJournalStatus.Active && NextRunDate is { } next && next <= asOf;

    /// <summary>Records that the occurrence on <see cref="NextRunDate"/> was invoiced and moves to the next one.</summary>
    public DateOnly RecordRun()
    {
        if (NextRunDate is not { } occurrence || Status != RecurringJournalStatus.Active)
            throw new InvalidOperationException("This recurring invoice has no occurrence due.");

        LastRunDate = occurrence;
        OccurrencesGenerated++;
        NextRunDate = Advance(occurrence);
        CompleteIfExhausted();

        return occurrence;
    }

    private DateOnly Advance(DateOnly date) => RecurrenceCalendar.Next(Frequency, IntervalCount, StartDate, date);

    private void CompleteIfExhausted()
    {
        if ((EndDate is { } end && NextRunDate > end) || (MaxOccurrences is { } max && OccurrencesGenerated >= max))
        {
            Status = RecurringJournalStatus.Completed;
            NextRunDate = null;
        }
    }
}

public sealed class RecurringSalesInvoiceLine : AuditableEntity
{
    public Guid RecurringSalesInvoiceId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid? ItemId { get; private set; }

    public string? Description { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public InvoiceDiscountType? DiscountType { get; private set; }

    public decimal DiscountValue { get; private set; }

    public Guid? RevenueAccountId { get; private set; }

    public Guid? TaxCodeId { get; private set; }

    public Guid? TaxGroupId { get; private set; }

    private RecurringSalesInvoiceLine()
    {
    }

    internal void CopyFrom(RecurringSalesInvoiceLine other)
    {
        ItemId = other.ItemId;
        Description = other.Description;
        Quantity = other.Quantity;
        UnitPrice = other.UnitPrice;
        DiscountType = other.DiscountType;
        DiscountValue = other.DiscountValue;
        RevenueAccountId = other.RevenueAccountId;
        TaxCodeId = other.TaxCodeId;
        TaxGroupId = other.TaxGroupId;
    }

    internal static RecurringSalesInvoiceLine Create(Guid recurringSalesInvoiceId, int lineNumber, RecurringSalesInvoiceLineDraft draft)
    {
        if (draft.ItemId is null && string.IsNullOrWhiteSpace(draft.Description))
            throw new ArgumentException($"Line {lineNumber} needs an item or a description.", nameof(draft));

        if (draft.Quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(draft), $"Line {lineNumber}'s quantity must be positive.");

        if (draft.UnitPrice < 0 || draft.DiscountValue < 0)
            throw new ArgumentOutOfRangeException(nameof(draft), $"Line {lineNumber}'s price and discount cannot be negative.");

        if (draft.TaxCodeId is not null && draft.TaxGroupId is not null)
            throw new ArgumentException($"Line {lineNumber} takes a tax code or a tax group, not both.", nameof(draft));

        return new RecurringSalesInvoiceLine
        {
            RecurringSalesInvoiceId = recurringSalesInvoiceId,
            LineNumber = lineNumber,
            ItemId = draft.ItemId,
            Description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim(),
            Quantity = draft.Quantity,
            UnitPrice = draft.UnitPrice,
            DiscountType = draft.DiscountType,
            DiscountValue = draft.DiscountValue,
            RevenueAccountId = draft.RevenueAccountId,
            TaxCodeId = draft.TaxCodeId,
            TaxGroupId = draft.TaxGroupId,
        };
    }
}

/// <summary>One invoiced occurrence. Its (recurring invoice, occurrence date) pair is unique in the database, so a retried
/// or overlapping generation fails to save a second invoice for the same occurrence (spec §164).</summary>
public sealed class RecurringSalesInvoiceRun : AuditableEntity
{
    public Guid RecurringSalesInvoiceId { get; private set; }

    public DateOnly OccurrenceDate { get; private set; }

    public Guid SalesInvoiceId { get; private set; }

    public DateTimeOffset GeneratedAt { get; private set; }

    private RecurringSalesInvoiceRun()
    {
    }

    public static RecurringSalesInvoiceRun Create(Guid recurringSalesInvoiceId, DateOnly occurrenceDate, Guid salesInvoiceId, DateTimeOffset generatedAt) =>
        new()
        {
            RecurringSalesInvoiceId = recurringSalesInvoiceId,
            OccurrenceDate = occurrenceDate,
            SalesInvoiceId = salesInvoiceId,
            GeneratedAt = generatedAt,
        };
}
