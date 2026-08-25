using GreenLand.Domain.Common;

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

    public Guid JournalEntryId { get; private set; }

    public SupplierPaymentStatus Status { get; private set; }

    private readonly List<SupplierPaymentAllocation> _allocations = [];

    public IReadOnlyCollection<SupplierPaymentAllocation> Allocations => _allocations.AsReadOnly();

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
        decimal unappliedAmount = 0m)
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
            Status = SupplierPaymentStatus.Posted
        };

        var number = numberFactory(payment.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Payment number is required.", nameof(numberFactory));

        payment.Number = number.Trim();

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

    /// <summary>Mirrors <see cref="CustomerPayment.Cancel"/> for the AP side.</summary>
    public void Cancel()
    {
        if (Status != SupplierPaymentStatus.Posted)
            throw new InvalidOperationException($"Cannot cancel a payment in {Status} status.");

        Status = SupplierPaymentStatus.Cancelled;
    }
}
