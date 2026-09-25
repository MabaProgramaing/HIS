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
}
