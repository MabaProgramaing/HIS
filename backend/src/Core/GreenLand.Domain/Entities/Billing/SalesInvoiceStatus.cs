namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §16, §11. Posting an invoice creates its GL journal entry (Dr Receivable, Cr
/// Revenue); voiding a Posted invoice reverses that entry rather than deleting the invoice. Payment
/// Status (spec §79) supports the "many payments settle one invoice" half of Payment Allocation
/// (spec §80) -- PartiallyPaid/Paid driven by <see cref="SalesInvoice.AmountPaid"/> reaching the
/// invoice's Amount. The reverse half (one payment settling many invoices) and Overpaid/Refunded are
/// still not built -- a payment that would exceed the remaining balance is rejected, not accepted.</summary>
public enum SalesInvoiceStatus
{
    Draft = 1,
    Posted = 2,
    Voided = 3,
    Cancelled = 4,
    Paid = 5,
    PartiallyPaid = 6
}
