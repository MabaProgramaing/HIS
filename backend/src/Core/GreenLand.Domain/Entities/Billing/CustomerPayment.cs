using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Billing;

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
/// been applied the original advance can no longer be <see cref="Cancel"/>led. That remaining
/// credit can also be paid back out as cash instead of ever being applied, via <see cref="RefundCredit"/>
/// (spec §81 Refund Engine) -- tracked in its own <see cref="Refunds"/> collection alongside
/// <see cref="CreditApplications"/>, since a refund also posts its own independent Journal Entry and
/// also blocks <see cref="Cancel"/> for the same reason.</summary>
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

    /// <summary>The currency the payment moved in (spec §44) -- always the currency of the invoices it settles. Null only
    /// on payments from before multi-currency; like every payment with no <see cref="ExchangeRateSource"/>, base currency.</summary>
    /// <summary>The group company that received/made the payment -- its invoices' company, or the one an advance was
    /// recorded for. Every line the payment, its credit applications and refunds post is tagged with it.</summary>
    public Guid? CompanyId { get; private set; }

    /// <summary>The branch the document was raised at (spec §7); its journal lines carry it. Null when not tracked.</summary>
    public Guid? BranchId { get; private set; }

    public void AssignBranch(Guid? branchId)
    {
        if (branchId == Guid.Empty)
            throw new ArgumentException("Branch cannot be an empty id.", nameof(branchId));

        BranchId = branchId;
    }

    public string? CurrencyCode { get; private set; }

    /// <summary>The rate in force on the payment date, at which the cash side was converted to the base currency.</summary>
    public decimal ExchangeRate { get; private set; } = 1m;

    public DateOnly? ExchangeRateDate { get; private set; }

    public ExchangeRateSource? ExchangeRateSource { get; private set; }

    /// <summary>Realized exchange gain (positive) or loss (negative) in the base currency (spec §46): what the cash was
    /// worth at <see cref="ExchangeRate"/> against what the settled invoices were booked at on the receivable. Zero for a
    /// base-currency payment.</summary>
    public decimal RealizedExchangeDifference { get; private set; }

    /// <summary>What cash rounding wrote off, in the payment's currency: positive when the customer paid that much less
    /// than the invoices it settled (the allocations record the full amounts settled), negative when more. The cash
    /// actually received is <see cref="Amount"/> less this.</summary>
    public decimal CashRoundingDifference { get; private set; }

    /// <summary>The external number this payment was recorded from -- a bank/wire reference or a cheque number -- as keyed
    /// (spec §102 duplicate detection). Optional: not every payment method carries one.</summary>
    public string? PaymentReference { get; private set; }

    /// <summary><see cref="PaymentReference"/> reduced to its letters and digits, upper-cased. Uniqueness is enforced on this, per customer.</summary>
    public string? PaymentReferenceKey { get; private set; }

    public CustomerPaymentStatus Status { get; private set; }

    private readonly List<CustomerPaymentAllocation> _allocations = [];

    public IReadOnlyCollection<CustomerPaymentAllocation> Allocations => _allocations.AsReadOnly();

    private readonly List<CustomerPaymentCreditApplication> _creditApplications = [];

    /// <summary>See the type's own remarks for why this is a separate collection from
    /// <see cref="Allocations"/>.</summary>
    public IReadOnlyCollection<CustomerPaymentCreditApplication> CreditApplications => _creditApplications.AsReadOnly();

    private readonly List<CustomerPaymentRefund> _refunds = [];

    /// <summary>See the type's own remarks for why this is a separate collection from
    /// <see cref="CreditApplications"/>.</summary>
    public IReadOnlyCollection<CustomerPaymentRefund> Refunds => _refunds.AsReadOnly();

    /// <summary>How much of <see cref="UnappliedAmount"/> has not yet been drawn down via
    /// <see cref="ApplyCredit"/> or paid back out via <see cref="RefundCredit"/>.</summary>
    public decimal RemainingCredit => UnappliedAmount - _creditApplications.Sum(a => a.Amount) - _refunds.Sum(r => r.Amount);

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
        Guid? advanceAccountId = null,
        string? paymentReference = null,
        DocumentCurrency? currency = null,
        Guid? companyId = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (companyId == Guid.Empty)
            throw new ArgumentException("Company cannot be an empty id.", nameof(companyId));

        currency = currency?.Validated();

        if (unappliedAmount > 0 && currency is { IsBaseCurrency: false })
            throw new ArgumentException("An advance is held in the base currency only.", nameof(currency));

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

        var referenceKey = ExternalReferenceKey.Normalize(paymentReference);

        if (!string.IsNullOrWhiteSpace(paymentReference) && referenceKey is null)
            throw new ArgumentException("The payment reference must contain at least one letter or digit.", nameof(paymentReference));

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
            PaymentReference = referenceKey is null ? null : paymentReference!.Trim(),
            PaymentReferenceKey = referenceKey,
            CurrencyCode = currency?.Code,
            ExchangeRate = currency?.Rate ?? 1m,
            ExchangeRateDate = currency?.RateDate,
            ExchangeRateSource = currency?.Source,
            CompanyId = companyId,
            Status = CustomerPaymentStatus.Posted
        };

        var number = numberFactory(payment.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Payment number is required.", nameof(numberFactory));

        payment.Number = number.Trim();
        payment.AddDomainEvent(new CustomerPaymentReceivedDomainEvent(payment.Id));

        return payment;
    }

    /// <summary>Adds this payment's share of one invoice. A given invoice can only be allocated once
    /// per payment -- combine into a single, larger allocation instead of adding it twice.</summary>
    /// <param name="baseAmount">What the allocation cleared off the receivable in the base currency, at the invoice's own
    /// rate -- kept so cancelling the payment puts back exactly that. Defaults to <paramref name="amount"/>, which is only
    /// right for a base-currency payment.</param>
    public void AddAllocation(Guid salesInvoiceId, decimal amount, decimal? baseAmount = null)
    {
        if (_allocations.Any(a => a.SalesInvoiceId == salesInvoiceId))
            throw new ArgumentException("This payment already has an allocation for that invoice.", nameof(salesInvoiceId));

        var allocation = CustomerPaymentAllocation.Create(salesInvoiceId, amount, baseAmount ?? SameInBase(amount));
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

    /// <summary>Pays this payment's <see cref="RemainingCredit"/> back out as cash instead of ever
    /// applying it to an invoice (spec §81 Refund Engine's Customer Refund). The application layer
    /// posts the corresponding Journal Entry (Dr <see cref="AdvanceAccountId"/>, Cr the caller-chosen
    /// cash account) -- this only records that the refund happened, the same division of
    /// responsibility as <see cref="ApplyCredit"/>.</summary>
    public void RefundCredit(Guid cashAccountId, decimal amount)
    {
        if (amount > RemainingCredit)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot refund {amount} -- only {RemainingCredit} of credit remains on this payment.");

        var refund = CustomerPaymentRefund.Create(cashAccountId, amount);
        refund.AssignToPayment(Id);
        _refunds.Add(refund);
    }

    /// <summary>Undoes a mistakenly-recorded payment: the application layer reverses this payment's
    /// <see cref="JournalEntry"/> and rolls back <see cref="Amount"/> paid on every allocated invoice
    /// separately, then calls this to mark the payment itself as no longer standing. Distinct from
    /// <see cref="RefundCredit"/> (spec §81 Refund Engine) -- this only corrects a recording mistake
    /// with no money modeled as leaving the business, the same distinction <see cref="JournalEntry.MarkReversed"/>
    /// draws for GL entries, whereas a refund is a deliberate, real cash payout. Rejected once any
    /// credit has been applied or refunded (see <see cref="CreditApplications"/>'s remarks) -- those
    /// applications and refunds posted their own independent entries this Cancel doesn't know about,
    /// so reversing just the original advance's cash receipt would leave the ledger inconsistent with
    /// what actually happened to that money.</summary>
    public void Cancel()
    {
        if (Status != CustomerPaymentStatus.Posted)
            throw new InvalidOperationException($"Cannot cancel a payment in {Status} status.");

        if (_creditApplications.Count > 0)
            throw new InvalidOperationException("Cannot cancel a payment that already has credit applied against an invoice.");

        if (_refunds.Count > 0)
            throw new InvalidOperationException("Cannot cancel a payment that already has a refund issued against it.");

        Status = CustomerPaymentStatus.Cancelled;
    }

    /// <summary>Records the realized exchange difference the payment's entry posted (spec §46).</summary>
    public void RecordCashRounding(decimal difference) => CashRoundingDifference = difference;

    public void RecordRealizedExchangeDifference(decimal amount)
    {
        if (amount != 0 && ExchangeRateSource is null)
            throw new InvalidOperationException("A base-currency payment has no exchange difference.");

        RealizedExchangeDifference = amount;
    }

    private decimal SameInBase(decimal amount) => ExchangeRateSource is null
        ? amount
        : throw new InvalidOperationException($"Payment '{Number}' is in {CurrencyCode} -- each allocation's base-currency value must be given.");
}
