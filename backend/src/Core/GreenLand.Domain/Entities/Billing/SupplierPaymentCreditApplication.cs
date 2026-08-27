namespace GreenLand.Domain.Entities.Billing;

/// <summary>Mirrors <see cref="CustomerPaymentCreditApplication"/> for the AP side.</summary>
public sealed class SupplierPaymentCreditApplication
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid SupplierPaymentId { get; private set; }

    public Guid PurchaseInvoiceId { get; private set; }

    public decimal Amount { get; private set; }

    private SupplierPaymentCreditApplication()
    {
    }

    internal static SupplierPaymentCreditApplication Create(Guid purchaseInvoiceId, decimal amount)
    {
        if (purchaseInvoiceId == Guid.Empty)
            throw new ArgumentException("Purchase invoice is required.", nameof(purchaseInvoiceId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Credit application amount must be greater than zero.");

        return new SupplierPaymentCreditApplication
        {
            PurchaseInvoiceId = purchaseInvoiceId,
            Amount = amount
        };
    }

    internal void AssignToPayment(Guid supplierPaymentId) => SupplierPaymentId = supplierPaymentId;
}
