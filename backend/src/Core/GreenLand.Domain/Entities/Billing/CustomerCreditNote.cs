using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A non-cash reduction of a <see cref="SalesInvoice"/>'s balance -- a goodwill
/// adjustment, pricing correction, or similar reason no money changes hands for (spec §10's
/// Customer Credit Notes). Recording one is itself the source event, like <see cref="CustomerPayment"/>
/// -- the application layer builds and posts the Journal Entry (Dr the invoice's own revenue
/// account, Cr its receivable account) in the same handler that creates this record, and calls
/// <see cref="SalesInvoice.ApplyCreditNote"/> separately on the target invoice. No cancellation in
/// this first slice -- mirrors how <see cref="CustomerPayment"/> shipped without <c>Cancel</c>
/// until a later slice added it.</summary>
public sealed class CustomerCreditNote : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    public Guid SalesInvoiceId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly CreditNoteDate { get; private set; }

    public string? Description { get; private set; }

    public decimal Amount { get; private set; }

    public Guid JournalEntryId { get; private set; }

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
        string? description = null)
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

        var creditNote = new CustomerCreditNote
        {
            CustomerId = customerId,
            SalesInvoiceId = salesInvoiceId,
            FiscalPeriodId = fiscalPeriodId,
            CreditNoteDate = creditNoteDate,
            Description = description?.Trim(),
            Amount = amount,
            JournalEntryId = journalEntryId
        };

        var number = numberFactory(creditNote.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Credit note number is required.", nameof(numberFactory));

        creditNote.Number = number.Trim();

        return creditNote;
    }
}
