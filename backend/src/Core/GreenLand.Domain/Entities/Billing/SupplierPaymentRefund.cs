namespace GreenLand.Domain.Entities.Billing;

/// <summary>Mirrors <see cref="CustomerPaymentRefund"/> for the AP side (spec §81's Supplier
/// Refund) -- cash received back from a supplier for an advance that turned out not to be needed
/// against any invoice.</summary>
public sealed class SupplierPaymentRefund
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid SupplierPaymentId { get; private set; }

    public Guid CashAccountId { get; private set; }

    public decimal Amount { get; private set; }

    private SupplierPaymentRefund()
    {
    }

    internal static SupplierPaymentRefund Create(Guid cashAccountId, decimal amount)
    {
        if (cashAccountId == Guid.Empty)
            throw new ArgumentException("Cash account is required.", nameof(cashAccountId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Refund amount must be greater than zero.");

        return new SupplierPaymentRefund
        {
            CashAccountId = cashAccountId,
            Amount = amount
        };
    }

    internal void AssignToPayment(Guid supplierPaymentId) => SupplierPaymentId = supplierPaymentId;
}
