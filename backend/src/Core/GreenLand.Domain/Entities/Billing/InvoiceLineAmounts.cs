namespace GreenLand.Domain.Entities.Billing;

/// <summary>The arithmetic shared by <see cref="SalesInvoiceLine"/> and <see cref="PurchaseInvoiceLine"/>:
/// gross, less discount, gives net; tax is charged on net. Rounded to the 4 decimals every money
/// column in this module is stored at, so what is computed is exactly what is persisted.</summary>
internal sealed record InvoiceLineAmounts(decimal Gross, decimal Discount, decimal Net, decimal Tax)
{
    public static InvoiceLineAmounts Compute(
        decimal quantity, decimal unitPrice, InvoiceDiscountType? discountType, decimal discountValue, InvoiceLineTax? tax)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");

        if (unitPrice <= 0)
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Unit price must be greater than zero.");

        if (discountValue < 0)
            throw new ArgumentOutOfRangeException(nameof(discountValue), "Discount cannot be negative.");

        if (discountType is null && discountValue != 0)
            throw new ArgumentException("A discount value needs a discount type.", nameof(discountValue));

        if (discountType == InvoiceDiscountType.Percentage && discountValue > 100)
            throw new ArgumentOutOfRangeException(nameof(discountValue), "A percentage discount cannot exceed 100.");

        var gross = Math.Round(quantity * unitPrice, 4);

        var discount = discountType switch
        {
            InvoiceDiscountType.Percentage => Math.Round(gross * discountValue / 100m, 4),
            InvoiceDiscountType.FixedAmount => discountValue,
            _ => 0m,
        };

        var net = gross - discount;

        // A fully discounted line would post nothing to revenue/expense yet still be a line -- and a
        // zero taxable base cannot be recorded as a tax transaction -- so it is rejected up front.
        if (net <= 0)
            throw new ArgumentOutOfRangeException(nameof(discountValue), $"The discount ({discount}) must be less than the line amount ({gross}).");

        var taxAmount = tax?.Apply(net).Sum(c => c.TaxAmount) ?? 0m;

        return new InvoiceLineAmounts(gross, discount, net, taxAmount);
    }
}
