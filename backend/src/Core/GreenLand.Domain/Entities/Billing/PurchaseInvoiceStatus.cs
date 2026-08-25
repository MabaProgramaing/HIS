namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §14, §11. Posting an invoice creates its GL journal entry (Dr Expense, Cr
/// Payable); voiding a Posted invoice reverses that entry rather than deleting the invoice. Paid
/// (spec §79 Payment Status) mirrors SalesInvoiceStatus.Paid -- full-payment-only, no Partially
/// Paid/Overpaid.</summary>
public enum PurchaseInvoiceStatus
{
    Draft = 1,
    Posted = 2,
    Voided = 3,
    Cancelled = 4,
    Paid = 5
}
