using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One charged line of a <see cref="SalesInvoice"/> (spec §16). <see cref="ItemId"/> names the
/// Inventory item when the line sells one; a service charge has no item and is identified by its
/// <see cref="Description"/> instead. Amounts are fixed when the line is added -- a Draft is replaced
/// by cancelling it, not edited -- so what the customer was shown is what posts.</summary>
public sealed class SalesInvoiceLine : AuditableEntity
{
    public Guid SalesInvoiceId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid? ItemId { get; private set; }

    public string? Description { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public InvoiceDiscountType? DiscountType { get; private set; }

    public decimal DiscountValue { get; private set; }

    public decimal DiscountAmount { get; private set; }

    public decimal NetAmount { get; private set; }

    public Guid RevenueAccountId { get; private set; }

    public Guid? TaxCodeId { get; private set; }

    public Guid? TaxGroupId { get; private set; }

    public decimal TaxAmount { get; private set; }

    public decimal GrossAmount => NetAmount + DiscountAmount;

    public decimal LineTotal => NetAmount + TaxAmount;

    private SalesInvoiceLine()
    {
    }

    internal static SalesInvoiceLine Create(
        int lineNumber,
        Guid? itemId,
        string? description,
        decimal quantity,
        decimal unitPrice,
        InvoiceDiscountType? discountType,
        decimal discountValue,
        Guid revenueAccountId,
        InvoiceLineTax? tax)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item cannot be an empty id.", nameof(itemId));

        if (itemId is null && string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("A line without an item needs a description.", nameof(description));

        if (revenueAccountId == Guid.Empty)
            throw new ArgumentException("Revenue account is required.", nameof(revenueAccountId));

        var amounts = InvoiceLineAmounts.Compute(quantity, unitPrice, discountType, discountValue, tax);

        return new SalesInvoiceLine
        {
            LineNumber = lineNumber,
            ItemId = itemId,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            DiscountType = discountType,
            DiscountValue = discountValue,
            DiscountAmount = amounts.Discount,
            NetAmount = amounts.Net,
            RevenueAccountId = revenueAccountId,
            TaxCodeId = tax?.TaxCodeId,
            TaxGroupId = tax?.TaxGroupId,
            TaxAmount = amounts.Tax,
        };
    }

    internal void AssignToInvoice(Guid salesInvoiceId) => SalesInvoiceId = salesInvoiceId;
}
