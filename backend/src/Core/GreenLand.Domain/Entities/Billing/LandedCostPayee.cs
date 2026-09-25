namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Who bills an additional charge, which decides the liability it is accrued against.
///
/// Neither side credits Accounts Payable directly: the payable subledger is the set of posted purchase
/// invoices, so a payable booked by any other document would put the AP control account out of step with
/// what is owed to each supplier. The charge is accrued instead, and the invoice that bills it clears the
/// accrual -- the same shape Goods-Received-Not-Invoiced already has for the goods themselves.
/// </summary>
public enum LandedCostPayee
{
    /// <summary>On the goods supplier's own invoice. Accrued to Goods-Received-Not-Invoiced, which that
    /// invoice already clears once linked to the receipt (every line of a linked invoice debits GRNI).</summary>
    GoodsSupplier = 1,

    /// <summary>Billed separately by someone else -- a freight forwarder, customs broker or insurer. Accrued
    /// to the credit account of the <c>LandedCostPosted</c> posting rule, which that party's own purchase
    /// invoice then debits.</summary>
    ThirdParty = 2,
}
