using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A payment received against one <see cref="SalesInvoice"/> (spec §78-80 Payment Engine).
/// Full-amount settlement only -- no partial payments, no many-to-many Payment Allocation (spec §80
/// describes one payment settling several invoices and vice versa; not built here). Recording a
/// payment is itself the source event (like a bank statement line), not a draft awaiting review, so
/// unlike <see cref="SalesInvoice"/> there is no separate create-then-post step -- the application
/// layer builds and posts the Journal Entry in the same handler that creates this record.</summary>
public sealed class CustomerPayment : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    public Guid SalesInvoiceId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly PaymentDate { get; private set; }

    public string? Description { get; private set; }

    public Guid CashAccountId { get; private set; }

    public decimal Amount { get; private set; }

    public Guid JournalEntryId { get; private set; }

    private CustomerPayment()
    {
    }

    public static CustomerPayment Create(
        Func<Guid, string> numberFactory,
        Guid customerId,
        Guid salesInvoiceId,
        Guid fiscalPeriodId,
        DateOnly paymentDate,
        Guid cashAccountId,
        decimal amount,
        Guid journalEntryId,
        string? description = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (salesInvoiceId == Guid.Empty)
            throw new ArgumentException("Sales invoice is required.", nameof(salesInvoiceId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (cashAccountId == Guid.Empty)
            throw new ArgumentException("Cash account is required.", nameof(cashAccountId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        var payment = new CustomerPayment
        {
            CustomerId = customerId,
            SalesInvoiceId = salesInvoiceId,
            FiscalPeriodId = fiscalPeriodId,
            PaymentDate = paymentDate,
            Description = description?.Trim(),
            CashAccountId = cashAccountId,
            Amount = amount,
            JournalEntryId = journalEntryId
        };

        var number = numberFactory(payment.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Payment number is required.", nameof(numberFactory));

        payment.Number = number.Trim();

        return payment;
    }
}
