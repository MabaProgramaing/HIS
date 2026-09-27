namespace GreenLand.Domain.Entities.Billing;

/// <summary>The AP mirror of <see cref="CustomerPaymentAllocation"/> -- one invoice's share of a
/// <see cref="SupplierPayment"/>.</summary>
public sealed class SupplierPaymentAllocation
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid SupplierPaymentId { get; private set; }

    public Guid PurchaseInvoiceId { get; private set; }

    public decimal Amount { get; private set; }

    /// <summary>What this allocation cleared off the invoice's account in the base currency, at the invoice's own rate.</summary>
    public decimal BaseAmount { get; private set; }

    private SupplierPaymentAllocation()
    {
    }

    internal static SupplierPaymentAllocation Create(Guid purchaseInvoiceId, decimal amount, decimal baseAmount)
    {
        if (purchaseInvoiceId == Guid.Empty)
            throw new ArgumentException("Purchase invoice is required.", nameof(purchaseInvoiceId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Allocation amount must be greater than zero.");

        if (baseAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(baseAmount), "The base-currency amount cannot be negative.");

        return new SupplierPaymentAllocation
        {
            PurchaseInvoiceId = purchaseInvoiceId,
            Amount = amount,
            BaseAmount = baseAmount
        };
    }

    internal void AssignToPayment(Guid supplierPaymentId) => SupplierPaymentId = supplierPaymentId;
}
