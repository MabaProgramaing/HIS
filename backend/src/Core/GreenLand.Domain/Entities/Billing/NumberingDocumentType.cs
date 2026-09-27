namespace GreenLand.Domain.Entities.Billing;

/// <summary>The Billing document types this session's Numbering Engine covers (spec §65-67) --
/// deliberately just the ones an external customer/supplier/tax authority actually sees the number
/// of (invoices, and the quotations, orders and delivery notes a customer is handed), not every
/// internal document (Journal Entries, payments, cheques, ...) that still uses its own ad-hoc
/// id-suffix string. See <see cref="NumberingSequence"/>'s own doc comment for why.</summary>
public enum NumberingDocumentType
{
    SalesInvoice = 1,
    PurchaseInvoice = 2,
    Quotation = 3,
    SalesOrder = 4,
    DeliveryNote = 5,
    SalesReturn = 6
}
