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
/// mixed into the normal allocate-to-invoices flow. That credit can later be drawn down against a
/// new invoice via <see cref="ApplyCredit"/>, tracked in a separate <see cref="CreditApplications"/>
/// collection (deliberately not reusing <see cref="Allocations"/> -- see that property's own
/// remarks) -- each application posts its own independent Journal Entry, so once any credit has
/// been applied the original advance can no longer be <see cref="Cancel"/>led.</summary>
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

    /// <summary>The portion of <see cref="Amount"/> not allocated to any invoice at recording time --
    /// an advance/"on account" balance (spec §80, §14 Supplier Advances). Always zero for a normal
    /// allocate-to-invoices payment; fixed at <see cref="Create"/> time and never changes afterward --
    /// <see cref="RemainingCredit"/> is what actually shrinks as <see cref="ApplyCredit"/> draws it
    /// down.</summary>
    public decimal UnappliedAmount { get; private set; }

    /// <summary>The account credited for <see cref="UnappliedAmount"/> at recording time (e.g.
    /// "Customer Advances") -- null for a normal payment with no unapplied portion. Needed by
    /// <see cref="ApplyCredit"/>'s application layer to know which account to debit when drawing
    /// the credit down against a new invoice.</summary>
    public Guid? AdvanceAccountId { get; private set; }

    public Guid JournalEntryId { get; private set; }

    public CustomerPaymentStatus Status { get; private set; }

    private readonly List<CustomerPaymentAllocation> _allocations = [];

    public IReadOnlyCollection<CustomerPaymentAllocation> Allocations => _allocations.AsReadOnly();

    private readonly List<CustomerPaymentCreditApplication> _creditApplications = [];

    /// <summary>See the type's own remarks for why this is a separate collection from
    /// <see cref="Allocations"/>.</summary>
    public IReadOnlyCollection<CustomerPaymentCreditApplication> CreditApplications => _creditApplications.AsReadOnly();

    /// <summary>How much of <see cref="UnappliedAmount"/> has not yet been drawn down via
    /// <see cref="ApplyCredit"/>.</summary>
    public decimal RemainingCredit => UnappliedAmount - _creditApplications.Sum(a => a.Amount);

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
        decimal unappliedAmount = 0m,
        Guid? advanceAccountId = null)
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

        if (unappliedAmount > 0 && (advanceAccountId is null || advanceAccountId == Guid.Empty))
            throw new ArgumentException("Advance account is required when there is an unapplied amount.", nameof(advanceAccountId));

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
            AdvanceAccountId = advanceAccountId,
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

    /// <summary>Draws down this payment's <see cref="RemainingCredit"/> against a new invoice. The
    /// application layer posts the corresponding Journal Entry (Dr <see cref="AdvanceAccountId"/>,
    /// Cr the invoice's receivable account) and calls <see cref="SalesInvoice.ApplyPayment"/>
    /// separately -- this only records that the draw-down happened, mirroring how
    /// <see cref="AddAllocation"/> only records an allocation rather than building the entry itself.</summary>
    public void ApplyCredit(Guid salesInvoiceId, decimal amount)
    {
        if (amount > RemainingCredit)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot apply {amount} -- only {RemainingCredit} of credit remains on this payment.");

        var application = CustomerPaymentCreditApplication.Create(salesInvoiceId, amount);
        application.AssignToPayment(Id);
        _creditApplications.Add(application);
    }

    /// <summary>Undoes a mistakenly-recorded payment: the application layer reverses this payment's
    /// <see cref="JournalEntry"/> and rolls back <see cref="Amount"/> paid on every allocated invoice
    /// separately, then calls this to mark the payment itself as no longer standing. Not a refund
    /// (spec §81 Refund Engine) -- no money is modeled as leaving the business, this only corrects a
    /// recording mistake, the same distinction <see cref="JournalEntry.MarkReversed"/> draws for GL
    /// entries. Rejected once any credit has been applied (see <see cref="CreditApplications"/>'s
    /// remarks) -- those applications posted their own independent entries this Cancel doesn't know
    /// about, so reversing just the original advance's cash receipt would leave the ledger
    /// inconsistent with what actually happened to that money.</summary>
    public void Cancel()
    {
        if (Status != CustomerPaymentStatus.Posted)
            throw new InvalidOperationException($"Cannot cancel a payment in {Status} status.");

        if (_creditApplications.Count > 0)
            throw new InvalidOperationException("Cannot cancel a payment that already has credit applied against an invoice.");

        Status = CustomerPaymentStatus.Cancelled;
    }
}
