namespace GreenLand.Domain.Entities.Billing;

/// <summary>How a discount value is read (spec §42 Fixed Discount / Percentage Discount) -- for a manual
/// discount typed onto a line or invoice header, and for a <see cref="DiscountRule"/> alike. A fixed
/// amount comes off the whole line (or the whole invoice at the Invoice stage), never per unit.</summary>
public enum InvoiceDiscountType
{
    Percentage = 1,
    FixedAmount = 2,
}
