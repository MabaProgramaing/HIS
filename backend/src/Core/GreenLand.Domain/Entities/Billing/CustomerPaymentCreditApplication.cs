namespace GreenLand.Domain.Entities.Billing;

/// <summary>One invoice's share of a <see cref="CustomerPayment"/>'s <see cref="CustomerPayment.UnappliedAmount"/>
/// drawn down against it (spec §80's "payment on account", completing the advance recorded earlier).
/// Deliberately a separate collection from <see cref="CustomerPaymentAllocation"/> rather than reusing
/// it: an allocation always traces back to the payment's own original Journal Entry, which is exactly
/// what <see cref="CustomerPayment.Cancel"/> reverses -- a credit application posts its own, later,
/// independent Journal Entry (Dr the advance account, Cr the invoice's receivable account), so mixing
/// the two collections would make Cancel try to reverse ledger effects it never actually posted.
/// Mirrors <see cref="CustomerPaymentAllocation"/>'s child-of-aggregate shape otherwise.</summary>
public sealed class CustomerPaymentCreditApplication
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid CustomerPaymentId { get; private set; }

    public Guid SalesInvoiceId { get; private set; }

    public decimal Amount { get; private set; }

    private CustomerPaymentCreditApplication()
    {
    }

    internal static CustomerPaymentCreditApplication Create(Guid salesInvoiceId, decimal amount)
    {
        if (salesInvoiceId == Guid.Empty)
            throw new ArgumentException("Sales invoice is required.", nameof(salesInvoiceId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Credit application amount must be greater than zero.");

        return new CustomerPaymentCreditApplication
        {
            SalesInvoiceId = salesInvoiceId,
            Amount = amount
        };
    }

    internal void AssignToPayment(Guid customerPaymentId) => CustomerPaymentId = customerPaymentId;
}
