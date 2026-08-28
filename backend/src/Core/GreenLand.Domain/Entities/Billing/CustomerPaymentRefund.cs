namespace GreenLand.Domain.Entities.Billing;

/// <summary>Cash paid back out of a <see cref="CustomerPayment"/>'s <see cref="CustomerPayment.UnappliedAmount"/>
/// that turned out not to be needed against any invoice (spec §81 Refund Engine's Customer Refund).
/// A sibling of <see cref="CustomerPaymentCreditApplication"/>, not a variant of it: an application
/// draws the credit down into a receivable, a refund draws it down out of the business as cash --
/// different destinations, so kept as separate collections for the same reason
/// <see cref="CustomerPaymentAllocation"/> and <see cref="CustomerPaymentCreditApplication"/> are kept
/// separate (see that type's remarks). Records which account paid the cash out, mirroring how
/// <see cref="CustomerPaymentCreditApplication"/> records which invoice the credit went to.</summary>
public sealed class CustomerPaymentRefund
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid CustomerPaymentId { get; private set; }

    public Guid CashAccountId { get; private set; }

    public decimal Amount { get; private set; }

    private CustomerPaymentRefund()
    {
    }

    internal static CustomerPaymentRefund Create(Guid cashAccountId, decimal amount)
    {
        if (cashAccountId == Guid.Empty)
            throw new ArgumentException("Cash account is required.", nameof(cashAccountId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Refund amount must be greater than zero.");

        return new CustomerPaymentRefund
        {
            CashAccountId = cashAccountId,
            Amount = amount
        };
    }

    internal void AssignToPayment(Guid customerPaymentId) => CustomerPaymentId = customerPaymentId;
}
