using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One real tax event (spec §39), immutable once created -- one tax code applied to one
/// taxable amount. Recorded two ways: standalone (<c>RecordTaxTransactionCommand</c>), posting its own
/// two-line Journal Entry, or per taxed line of a posted Sales/Purchase Invoice, where
/// <see cref="JournalEntryId"/> is the invoice's own multi-line entry. <see cref="TaxAccountId"/> is
/// stored rather than inferred from the entry for exactly that reason -- an invoice entry has many
/// lines, so "the" tax line can't be picked out of it by debit/credit side alone.
/// <see cref="RateApplied"/> is a historical snapshot of the <see cref="TaxCode"/>'s rate at record
/// time, the same reasoning <see cref="JournalEntryLine.ExchangeRate"/> captures the rate at
/// posting time rather than always deferring to whatever the source record currently says.</summary>
public sealed class TaxTransaction : AuditableEntity
{
    public Guid TaxCodeId { get; private set; }

    public TaxDirection Direction { get; private set; }

    public DateOnly TransactionDate { get; private set; }

    public decimal TaxableAmount { get; private set; }

    public decimal RateApplied { get; private set; }

    public decimal TaxAmount { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public Guid JournalEntryId { get; private set; }

    public Guid TaxAccountId { get; private set; }

    public string? Description { get; private set; }

    /// <summary>The invoice line this tax was charged on, so a return of that line can take back exactly its
    /// tax. Null for a standalone transaction.</summary>
    public int? SourceLineNumber { get; private set; }

    /// <summary>Set on a reversal (a credit/debit note or a return taking tax back): the transaction whose
    /// tax it reverses. A reversal carries negative amounts so period totals net without special cases.</summary>
    public Guid? ReversesTaxTransactionId { get; private set; }

    public bool IsReversal => ReversesTaxTransactionId is not null;

    /// <summary>The group company whose tax this is (spec §47): each legal entity files its own return.</summary>
    public Guid? CompanyId { get; private set; }

    private TaxTransaction()
    {
    }

    public static TaxTransaction Create(
        Guid taxCodeId,
        TaxDirection direction,
        DateOnly transactionDate,
        decimal taxableAmount,
        decimal rateApplied,
        Guid fiscalPeriodId,
        Guid journalEntryId,
        Guid taxAccountId,
        string? description = null,
        RoundingRule? taxRounding = null)
    {
        if (taxCodeId == Guid.Empty)
            throw new ArgumentException("Tax code is required.", nameof(taxCodeId));

        if (taxableAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(taxableAmount), "Taxable amount must be positive.");

        if (rateApplied < 0)
            throw new ArgumentOutOfRangeException(nameof(rateApplied), "Applied rate cannot be negative.");

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        if (taxAccountId == Guid.Empty)
            throw new ArgumentException("Tax account is required.", nameof(taxAccountId));

        var taxAmount = (taxRounding ?? RoundingRules.Default.Tax).Round(taxableAmount * rateApplied / 100m);

        if (taxAmount <= 0)
            throw new ArgumentException("The computed tax amount must be positive -- a zero-rated transaction has no tax event to record.", nameof(rateApplied));

        return new TaxTransaction
        {
            TaxCodeId = taxCodeId,
            Direction = direction,
            TransactionDate = transactionDate,
            TaxableAmount = taxableAmount,
            RateApplied = rateApplied,
            TaxAmount = taxAmount,
            FiscalPeriodId = fiscalPeriodId,
            JournalEntryId = journalEntryId,
            TaxAccountId = taxAccountId,
            Description = description?.Trim()
        };
    }

    /// <summary>A zero-rated supply (spec §39-41): no tax is due, but the taxable amount must still reach the tax
    /// reports, which declare zero-rated sales and purchases separately. Kept apart from <see cref="Create"/> so a
    /// positive rate that happens to round to nothing is still refused there.</summary>
    public static TaxTransaction CreateZeroRated(
        Guid taxCodeId,
        TaxDirection direction,
        DateOnly transactionDate,
        decimal taxableAmount,
        Guid fiscalPeriodId,
        Guid journalEntryId,
        Guid taxAccountId,
        string? description = null)
    {
        if (taxCodeId == Guid.Empty)
            throw new ArgumentException("Tax code is required.", nameof(taxCodeId));

        if (taxableAmount <= 0)
            throw new ArgumentOutOfRangeException(nameof(taxableAmount), "Taxable amount must be positive.");

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        if (taxAccountId == Guid.Empty)
            throw new ArgumentException("Tax account is required.", nameof(taxAccountId));

        return new TaxTransaction
        {
            TaxCodeId = taxCodeId,
            Direction = direction,
            TransactionDate = transactionDate,
            TaxableAmount = taxableAmount,
            RateApplied = 0m,
            TaxAmount = 0m,
            FiscalPeriodId = fiscalPeriodId,
            JournalEntryId = journalEntryId,
            TaxAccountId = taxAccountId,
            Description = description?.Trim()
        };
    }

    /// <summary>Takes back part (or all) of this transaction's tax -- a credit note, debit note or return
    /// (spec §11, §184-185). Amounts are given positive and stored negative, at this transaction's own
    /// historical rate, code and account, so the reversal lands exactly where the original did.</summary>
    public TaxTransaction Reverse(
        decimal taxableAmount,
        decimal taxAmount,
        DateOnly transactionDate,
        Guid fiscalPeriodId,
        Guid journalEntryId,
        string? description = null)
    {
        if (IsReversal)
            throw new InvalidOperationException("A reversal cannot itself be reversed -- cancel the document that raised it.");

        if (taxableAmount <= 0 || taxableAmount > TaxableAmount)
            throw new ArgumentOutOfRangeException(nameof(taxableAmount), $"Reversed taxable amount must be between 0 and the original {TaxableAmount}.");

        if (taxAmount < 0 || taxAmount > TaxAmount)
            throw new ArgumentOutOfRangeException(nameof(taxAmount), $"Reversed tax must be between 0 and the original {TaxAmount}.");

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        return new TaxTransaction
        {
            TaxCodeId = TaxCodeId,
            Direction = Direction,
            TransactionDate = transactionDate,
            TaxableAmount = -taxableAmount,
            RateApplied = RateApplied,
            TaxAmount = -taxAmount,
            FiscalPeriodId = fiscalPeriodId,
            JournalEntryId = journalEntryId,
            TaxAccountId = TaxAccountId,
            SourceLineNumber = SourceLineNumber,
            ReversesTaxTransactionId = Id,
            CompanyId = CompanyId,
            Description = description?.Trim()
        };
    }

    public void AssignCompany(Guid? companyId)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        CompanyId = companyId;
    }

    /// <summary>Records which invoice line the tax was charged on.</summary>
    public void AttributeToLine(int lineNumber)
    {
        if (lineNumber <= 0)
            throw new ArgumentOutOfRangeException(nameof(lineNumber), "Line numbers start at 1.");

        SourceLineNumber = lineNumber;
    }
}
