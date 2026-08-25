using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A payment received from a customer, allocated across one or more
/// <see cref="SalesInvoice"/>s (spec §78-80 Payment Engine / Payment Allocation). Only the "one
/// payment settles several invoices" direction is modeled here via <see cref="Allocations"/> --
/// the reverse (one invoice settled by several payments) already works because nothing stops
/// creating several <see cref="CustomerPayment"/>s against the same invoice over time, each
/// checked against the invoice's live remaining balance at record time. Recording a payment is
/// itself the source event (like a bank statement line), not a draft awaiting review, so unlike
/// <see cref="SalesInvoice"/> there is no separate create-then-post step -- the application layer
/// builds and posts the Journal Entry in the same handler that creates this record. A payment can
/// also carry an <see cref="UnappliedAmount"/> (spec §80's "payment on account") received but not
/// yet allocated to any invoice -- recorded via a dedicated advance-recording command rather than
/// mixed into the normal allocate-to-invoices flow, and (in this slice) fixed at creation with no
/// way to later apply it to a new invoice.</summary>
public sealed class CustomerPayment : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid CustomerId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly PaymentDate { get; private set; }

    public string? Description { get; private set; }

    public Guid CashAccountId { get; private set; }

    /// <summary>The total received: the sum of <see cref="Allocations"/> plus
    /// <see cref="UnappliedAmount"/>.</summary>
    public decimal Amount { get; private set; }

    /// <summary>The portion of <see cref="Amount"/> not allocated to any invoice -- an advance/"on
    /// account" balance (spec §80, §14 Supplier Advances). Always zero for a normal
    /// allocate-to-invoices payment; set once at <see cref="Create"/> time for a dedicated advance
    /// and never changes afterward -- consuming it against a future invoice is not built.</summary>
    public decimal UnappliedAmount { get; private set; }

    public Guid JournalEntryId { get; private set; }

    public CustomerPaymentStatus Status { get; private set; }

    private readonly List<CustomerPaymentAllocation> _allocations = [];

    public IReadOnlyCollection<CustomerPaymentAllocation> Allocations => _allocations.AsReadOnly();

    private CustomerPayment()
    {
    }

    public static CustomerPayment Create(
        Func<Guid, string> numberFactory,
        Guid customerId,
        Guid fiscalPeriodId,
        DateOnly paymentDate,
        Guid cashAccountId,
        Guid journalEntryId,
        string? description = null,
        decimal unappliedAmount = 0m)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (customerId == Guid.Empty)
            throw new ArgumentException("Customer is required.", nameof(customerId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (cashAccountId == Guid.Empty)
            throw new ArgumentException("Cash account is required.", nameof(cashAccountId));

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        if (unappliedAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(unappliedAmount), "Unapplied amount cannot be negative.");

        var payment = new CustomerPayment
        {
            CustomerId = customerId,
            FiscalPeriodId = fiscalPeriodId,
            PaymentDate = paymentDate,
            Description = description?.Trim(),
            CashAccountId = cashAccountId,
            JournalEntryId = journalEntryId,
            Amount = unappliedAmount,
            UnappliedAmount = unappliedAmount,
            Status = CustomerPaymentStatus.Posted
        };

        var number = numberFactory(payment.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Payment number is required.", nameof(numberFactory));

        payment.Number = number.Trim();

        return payment;
    }

    /// <summary>Adds this payment's share of one invoice. A given invoice can only be allocated once
    /// per payment -- combine into a single, larger allocation instead of adding it twice.</summary>
    public void AddAllocation(Guid salesInvoiceId, decimal amount)
    {
        if (_allocations.Any(a => a.SalesInvoiceId == salesInvoiceId))
            throw new ArgumentException("This payment already has an allocation for that invoice.", nameof(salesInvoiceId));

        var allocation = CustomerPaymentAllocation.Create(salesInvoiceId, amount);
        allocation.AssignToPayment(Id);
        _allocations.Add(allocation);
        Amount += amount;
    }

    /// <summary>Undoes a mistakenly-recorded payment: the application layer reverses this payment's
    /// <see cref="JournalEntry"/> and rolls back <see cref="Amount"/> paid on every allocated invoice
    /// separately, then calls this to mark the payment itself as no longer standing. Not a refund
    /// (spec §81 Refund Engine) -- no money is modeled as leaving the business, this only corrects a
    /// recording mistake, the same distinction <see cref="JournalEntry.MarkReversed"/> draws for GL
    /// entries.</summary>
    public void Cancel()
    {
        if (Status != CustomerPaymentStatus.Posted)
            throw new InvalidOperationException($"Cannot cancel a payment in {Status} status.");

        Status = CustomerPaymentStatus.Cancelled;
    }
}
