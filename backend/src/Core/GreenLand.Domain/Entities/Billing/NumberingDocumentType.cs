namespace GreenLand.Domain.Entities.Billing;

/// <summary>The Billing document types this session's Numbering Engine covers (spec §65-67) --
/// deliberately just the two an external customer/supplier/tax authority actually sees the number
/// of, not every internal document (Journal Entries, payments, cheques, ...) that still uses its own
/// ad-hoc id-suffix string. See <see cref="NumberingSequence"/>'s own doc comment for why.</summary>
public enum NumberingDocumentType
{
    SalesInvoice = 1,
    PurchaseInvoice = 2
}
