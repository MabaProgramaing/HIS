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
        string? paymentReference = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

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
            Status = SupplierPaymentStatus.Posted
        };

        var number = numberFactory(payment.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Payment number is required.", nameof(numberFactory));

        payment.Number = number.Trim();
        payment.AddDomainEvent(new SupplierPaymentMadeDomainEvent(payment.Id));

        return payment;
    }

    public void AddAllocation(Guid purchaseInvoiceId, decimal amount)
    {
        if (_allocations.Any(a => a.PurchaseInvoiceId == purchaseInvoiceId))
            throw new ArgumentException("This payment already has an allocation for that invoice.", nameof(purchaseInvoiceId));

        var allocation = SupplierPaymentAllocation.Create(purchaseInvoiceId, amount);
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
}
