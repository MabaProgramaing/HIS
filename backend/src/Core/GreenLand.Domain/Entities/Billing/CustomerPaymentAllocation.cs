namespace GreenLand.Domain.Entities.Billing;

/// <summary>One invoice's share of a <see cref="CustomerPayment"/> (spec §80 Payment Allocation --
/// the "one payment settles several invoices" half). Mirrors <see cref="JournalEntryLine"/>'s
/// child-of-aggregate shape: a plain id, assigned to its parent only after the parent's own id
/// exists.</summary>
public sealed class CustomerPaymentAllocation
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid CustomerPaymentId { get; private set; }

    public Guid SalesInvoiceId { get; private set; }

    public decimal Amount { get; private set; }

    private CustomerPaymentAllocation()
    {
    }

    internal static CustomerPaymentAllocation Create(Guid salesInvoiceId, decimal amount)
    {
        if (salesInvoiceId == Guid.Empty)
            throw new ArgumentException("Sales invoice is required.", nameof(salesInvoiceId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Allocation amount must be greater than zero.");

        return new CustomerPaymentAllocation
        {
            SalesInvoiceId = salesInvoiceId,
            Amount = amount
        };
    }

    internal void AssignToPayment(Guid customerPaymentId) => CustomerPaymentId = customerPaymentId;
}
