using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>The AP mirror of <see cref="CustomerPayment"/> -- a payment made to a supplier,
/// allocated across one or more <see cref="PurchaseInvoice"/>s.</summary>
public sealed class SupplierPayment : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly PaymentDate { get; private set; }

    public string? Description { get; private set; }

    public Guid CashAccountId { get; private set; }

    /// <summary>The total received: the sum of <see cref="Allocations"/> plus
    /// <see cref="UnappliedAmount"/>.</summary>
    public decimal Amount { get; private set; }

    /// <summary>Mirrors <see cref="CustomerPayment.UnappliedAmount"/> for the AP side (a supplier
    /// advance, spec §14).</summary>
    public decimal UnappliedAmount { get; private set; }

    /// <summary>Mirrors <see cref="CustomerPayment.AdvanceAccountId"/> for the AP side.</summary>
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
    /// worth at <see cref="ExchangeRate"/> against what the settled invoices were booked at on the payable. Zero for a
    /// base-currency payment.</summary>
    public decimal RealizedExchangeDifference { get; private set; }

    /// <summary>The external number this payment was recorded from -- a bank/wire reference or a cheque number -- as keyed
    /// (spec §102 duplicate detection). Optional: not every payment method carries one.</summary>
    public string? PaymentReference { get; private set; }

    /// <summary><see cref="PaymentReference"/> reduced to its letters and digits, upper-cased. Uniqueness is enforced on this, per supplier.</summary>
    public string? PaymentReferenceKey { get; private set; }

    public SupplierPaymentStatus Status { get; private set; }

    private readonly List<SupplierPaymentAllocation> _allocations = [];

    public IReadOnlyCollection<SupplierPaymentAllocation> Allocations => _allocations.AsReadOnly();

    private readonly List<SupplierPaymentCreditApplication> _creditApplications = [];

    /// <summary>Mirrors <see cref="CustomerPayment.CreditApplications"/> for the AP side.</summary>
    public IReadOnlyCollection<SupplierPaymentCreditApplication> CreditApplications => _creditApplications.AsReadOnly();

    private readonly List<SupplierPaymentRefund> _refunds = [];

    /// <summary>Mirrors <see cref="CustomerPayment.Refunds"/> for the AP side.</summary>
    public IReadOnlyCollection<SupplierPaymentRefund> Refunds => _refunds.AsReadOnly();

    /// <summary>Mirrors <see cref="CustomerPayment.RemainingCredit"/> for the AP side.</summary>
    public decimal RemainingCredit => UnappliedAmount - _creditApplications.Sum(a => a.Amount) - _refunds.Sum(r => r.Amount);

    private SupplierPayment()
    {
    }

    public static SupplierPayment Create(
        Func<Guid, string> numberFactory,
        Guid supplierId,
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

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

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

        var payment = new SupplierPayment
        {
            SupplierId = supplierId,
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
            Status = SupplierPaymentStatus.Posted
        };

        var number = numberFactory(payment.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Payment number is required.", nameof(numberFactory));

        payment.Number = number.Trim();
        payment.AddDomainEvent(new SupplierPaymentMadeDomainEvent(payment.Id));

        return payment;
    }

    /// <param name="baseAmount">What the allocation cleared off the payable in the base currency, at the invoice's own
    /// rate -- kept so cancelling the payment puts back exactly that. Defaults to <paramref name="amount"/>, which is only
    /// right for a base-currency payment.</param>
    public void AddAllocation(Guid purchaseInvoiceId, decimal amount, decimal? baseAmount = null)
    {
        if (_allocations.Any(a => a.PurchaseInvoiceId == purchaseInvoiceId))
            throw new ArgumentException("This payment already has an allocation for that invoice.", nameof(purchaseInvoiceId));

        var allocation = SupplierPaymentAllocation.Create(purchaseInvoiceId, amount, baseAmount ?? SameInBase(amount));
        allocation.AssignToPayment(Id);
        _allocations.Add(allocation);
        Amount += amount;
    }

    /// <summary>Mirrors <see cref="CustomerPayment.ApplyCredit"/> for the AP side.</summary>
    public void ApplyCredit(Guid purchaseInvoiceId, decimal amount)
    {
        if (amount > RemainingCredit)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot apply {amount} -- only {RemainingCredit} of credit remains on this payment.");

        var application = SupplierPaymentCreditApplication.Create(purchaseInvoiceId, amount);
        application.AssignToPayment(Id);
        _creditApplications.Add(application);
    }

    /// <summary>Mirrors <see cref="CustomerPayment.RefundCredit"/> for the AP side.</summary>
    public void RefundCredit(Guid cashAccountId, decimal amount)
    {
        if (amount > RemainingCredit)
            throw new ArgumentOutOfRangeException(nameof(amount), $"Cannot refund {amount} -- only {RemainingCredit} of credit remains on this payment.");

        var refund = SupplierPaymentRefund.Create(cashAccountId, amount);
        refund.AssignToPayment(Id);
        _refunds.Add(refund);
    }

    /// <summary>Mirrors <see cref="CustomerPayment.Cancel"/> for the AP side.</summary>
    public void Cancel()
    {
        if (Status != SupplierPaymentStatus.Posted)
            throw new InvalidOperationException($"Cannot cancel a payment in {Status} status.");

        if (_creditApplications.Count > 0)
            throw new InvalidOperationException("Cannot cancel a payment that already has credit applied against an invoice.");

        if (_refunds.Count > 0)
            throw new InvalidOperationException("Cannot cancel a payment that already has a refund issued against it.");

        Status = SupplierPaymentStatus.Cancelled;
    }

    /// <summary>Records the realized exchange difference the payment's entry posted (spec §46).</summary>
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
