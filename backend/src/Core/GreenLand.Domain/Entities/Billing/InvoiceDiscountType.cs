namespace GreenLand.Domain.Entities.Billing;

/// <summary>How an invoice line's discount value is read. A configurable Discount Engine (spec §42-43)
/// is a separate piece of work; this is only enough for a line to carry the discount it was agreed at.</summary>
public enum InvoiceDiscountType
{
    Percentage = 1,
    FixedAmount = 2,
}
