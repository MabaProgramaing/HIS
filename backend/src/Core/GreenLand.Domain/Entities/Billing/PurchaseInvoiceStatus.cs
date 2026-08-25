namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §14, §11. Posting an invoice creates its GL journal entry (Dr Expense, Cr
/// Payable); voiding a Posted invoice reverses that entry rather than deleting the invoice. Payment
/// Status (spec §79) mirrors SalesInvoiceStatus -- PartiallyPaid/Paid driven by
/// <see cref="PurchaseInvoice.AmountPaid"/>, overpayment rejected rather than accepted.</summary>
public enum PurchaseInvoiceStatus
{
    Draft = 1,
    Posted = 2,
    Voided = 3,
    Cancelled = 4,
    Paid = 5,
    PartiallyPaid = 6
}
