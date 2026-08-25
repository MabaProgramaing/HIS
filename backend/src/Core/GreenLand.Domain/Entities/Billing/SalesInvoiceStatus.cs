namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §16, §11. Posting an invoice creates its GL journal entry (Dr Receivable, Cr
/// Revenue); voiding a Posted invoice reverses that entry rather than deleting the invoice.</summary>
public enum SalesInvoiceStatus
{
    Draft = 1,
    Posted = 2,
    Voided = 3,
    Cancelled = 4
}
