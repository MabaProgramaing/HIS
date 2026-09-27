using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>Mirrors <see cref="CustomerCreditNote"/> for the AP side (spec §14's Supplier Debit
/// Notes) -- a non-cash reduction of a <see cref="PurchaseInvoice"/>'s balance, e.g. for damaged
/// goods or a pricing correction the supplier agreed to.</summary>
public sealed class SupplierDebitNote : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid PurchaseInvoiceId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly DebitNoteDate { get; private set; }

    public string? Description { get; private set; }

    public decimal Amount { get; private set; }

    /// <summary>The part of <see cref="Amount"/> that is tax taken back off the invoice (spec §11) -- the
    /// rest reverses revenue/expense. Zero for notes issued before tax was reversed.</summary>
    public decimal TaxAmount { get; private set; }

    public decimal NetAmount => Amount - TaxAmount;

    /// <summary>What the note cleared off the invoice's account in the base currency, at the invoice's own rate -- kept so
    /// cancelling it puts back exactly that. <see cref="Amount"/> and <see cref="TaxAmount"/> are in the invoice's currency.</summary>
    public decimal BaseAmount { get; private set; }

    public Guid JournalEntryId { get; private set; }

    public SupplierDebitNoteStatus Status { get; private set; }

    private SupplierDebitNote()
    {
    }

    public static SupplierDebitNote Create(
        Func<Guid, string> numberFactory,
        Guid supplierId,
        Guid purchaseInvoiceId,
        Guid fiscalPeriodId,
        DateOnly debitNoteDate,
        Guid journalEntryId,
        decimal amount,
        string? description = null,
        decimal taxAmount = 0m,
        decimal? baseAmount = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (purchaseInvoiceId == Guid.Empty)
            throw new ArgumentException("Purchase invoice is required.", nameof(purchaseInvoiceId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Debit note amount must be greater than zero.");

        if (taxAmount < 0 || taxAmount > amount)
            throw new ArgumentOutOfRangeException(nameof(taxAmount), "Tax must be between zero and the note's amount.");

        if (baseAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(baseAmount), "The base-currency amount cannot be negative.");

        var debitNote = new SupplierDebitNote
        {
            SupplierId = supplierId,
            PurchaseInvoiceId = purchaseInvoiceId,
            FiscalPeriodId = fiscalPeriodId,
            DebitNoteDate = debitNoteDate,
            Description = description?.Trim(),
            Amount = amount,
            TaxAmount = taxAmount,
            BaseAmount = baseAmount ?? amount,
            JournalEntryId = journalEntryId,
            Status = SupplierDebitNoteStatus.Posted
        };

        var number = numberFactory(debitNote.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Debit note number is required.", nameof(numberFactory));

        debitNote.Number = number.Trim();

        return debitNote;
    }

    /// <summary>Mirrors <see cref="CustomerCreditNote.Cancel"/> for the AP side.</summary>
    public void Cancel()
    {
        if (Status != SupplierDebitNoteStatus.Posted)
            throw new InvalidOperationException($"Cannot cancel a debit note in {Status} status.");

        Status = SupplierDebitNoteStatus.Cancelled;
    }
}
