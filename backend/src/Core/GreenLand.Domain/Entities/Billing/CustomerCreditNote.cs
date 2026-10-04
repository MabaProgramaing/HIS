using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A non-cash reduction of a <see cref="SalesInvoice"/>'s balance -- a goodwill
/// adjustment, pricing correction, or similar reason no money changes hands for (spec §10's
/// Customer Credit Notes). Recording one is itself the source event, like <see cref="CustomerPayment"/>
/// -- the application layer builds and posts the Journal Entry (Dr the invoice's own revenue
/// account, Cr its receivable account) in the same handler that creates this record, and calls
/// <see cref="SalesInvoice.ApplyCreditNote"/> separately on the target invoice. Mirrors
/// <see cref="CustomerPayment"/>'s <see cref="Cancel"/> too: reverses the original entry and rolls
/// the invoice's <see cref="SalesInvoice.AmountCredited"/> back via <see cref="SalesInvoice.UndoCreditNote"/>.</summary>
public sealed class CustomerCreditNote : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    public Guid SalesInvoiceId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly CreditNoteDate { get; private set; }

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

    public CustomerCreditNoteStatus Status { get; private set; }

    private CustomerCreditNote()
    {
    }

    public static CustomerCreditNote Create(
        Func<Guid, string> numberFactory,
        Guid customerId,
        Guid salesInvoiceId,
        Guid fiscalPeriodId,
        DateOnly creditNoteDate,
        Guid journalEntryId,
        decimal amount,
        string? description = null,
        decimal taxAmount = 0m,
        decimal? baseAmount = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (salesInvoiceId == Guid.Empty)
            throw new ArgumentException("Sales invoice is required.", nameof(salesInvoiceId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Credit note amount must be greater than zero.");

        if (taxAmount < 0 || taxAmount > amount)
            throw new ArgumentOutOfRangeException(nameof(taxAmount), "Tax must be between zero and the note's amount.");

        if (baseAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(baseAmount), "The base-currency amount cannot be negative.");

        var creditNote = new CustomerCreditNote
        {
            CustomerId = customerId,
            SalesInvoiceId = salesInvoiceId,
            FiscalPeriodId = fiscalPeriodId,
            CreditNoteDate = creditNoteDate,
            Description = description?.Trim(),
            Amount = amount,
            TaxAmount = taxAmount,
            BaseAmount = baseAmount ?? amount,
            JournalEntryId = journalEntryId,
            Status = CustomerCreditNoteStatus.Posted
        };

        var number = numberFactory(creditNote.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Credit note number is required.", nameof(numberFactory));

        creditNote.Number = number.Trim();

        return creditNote;
    }

    /// <summary>Undoes a mistakenly-issued credit note: the application layer reverses this
    /// credit note's <see cref="JournalEntry"/> and rolls back the target invoice's
    /// <see cref="SalesInvoice.AmountCredited"/> separately, then calls this to mark the credit
    /// note itself as no longer standing.</summary>
    public void Cancel()
    {
        if (Status != CustomerCreditNoteStatus.Posted)
            throw new InvalidOperationException($"Cannot cancel a credit note in {Status} status.");

        Status = CustomerCreditNoteStatus.Cancelled;
    }
}
