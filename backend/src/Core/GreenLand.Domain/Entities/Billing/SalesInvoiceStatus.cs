namespace GreenLand.Domain.Entities.Billing;

/// <summary>Spec §16, §11. Posting an invoice creates its GL journal entry (Dr Receivable, Cr
/// Revenue); voiding a Posted invoice reverses that entry rather than deleting the invoice. Paid
/// (spec §79 Payment Status) is reached only via a full payment recorded against a Posted invoice --
/// this codebase doesn't yet support Partially Paid/Overpaid (spec §80 Payment Allocation is a
/// many-to-many engine not built here), so a Posted invoice is either fully Paid or still Posted.</summary>
public enum SalesInvoiceStatus
{
    Draft = 1,
    Posted = 2,
    Voided = 3,
    Cancelled = 4,
    Paid = 5
}
