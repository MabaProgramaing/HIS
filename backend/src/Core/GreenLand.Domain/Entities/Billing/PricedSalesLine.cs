using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// The priced shape every sales document line shares -- <see cref="QuotationLine"/>, <see cref="SalesOrderLine"/>
/// and <see cref="SalesInvoiceLine"/>. One definition so that a quotation, the order raised from it and the
/// invoice that bills it keep the same inputs (item, quantity, price, manual or picked discount, tax) and the
/// same Discount Engine results (spec §43), and a figure can be traced down the chain line by line (spec §75).
///
/// <see cref="DiscountType"/>/<see cref="DiscountValue"/> is the manual line discount as keyed and
/// <see cref="DiscountRuleSetId"/> a discount picked for the line instead; the three stage amounts are what
/// <see cref="InvoicePricing"/> actually applied, each with the rule behind it. Amounts are fixed when the
/// document is priced -- a draft is replaced, never edited -- so what the customer was shown is what carries on.
/// </summary>
public abstract class PricedSalesLine : AuditableEntity
{
    public int LineNumber { get; private set; }

    /// <summary>The Inventory item sold; null for a service, which is identified by its <see cref="Description"/>.</summary>
    public Guid? ItemId { get; private set; }

    public string? Description { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public InvoiceDiscountType? DiscountType { get; private set; }

    public decimal DiscountValue { get; private set; }

    public Guid? DiscountRuleSetId { get; private set; }

    public decimal LineDiscountAmount { get; private set; }

    public Guid? LineDiscountRuleId { get; private set; }

    public decimal ItemDiscountAmount { get; private set; }

    public Guid? ItemDiscountRuleId { get; private set; }

    /// <summary>This line's share of the document-level discount.</summary>
    public decimal InvoiceDiscountAmount { get; private set; }

    public Guid? InvoiceDiscountRuleId { get; private set; }

    /// <summary>All three stages together.</summary>
    public decimal DiscountAmount { get; private set; }

    public decimal NetAmount { get; private set; }

    /// <summary>What tax was charged on: <see cref="NetAmount"/>, or the gross when the calculation order
    /// taxes before discount.</summary>
    public decimal TaxableAmount { get; private set; }

    public Guid? TaxCodeId { get; private set; }

    public Guid? TaxGroupId { get; private set; }

    public decimal TaxAmount { get; private set; }

    public decimal GrossAmount => NetAmount + DiscountAmount;

    public decimal LineTotal => NetAmount + TaxAmount;

    protected void Price(int lineNumber, InvoiceLineDraft draft, InvoiceLinePricing pricing)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(pricing);

        if (draft.ItemId == Guid.Empty)
            throw new ArgumentException("Item cannot be an empty id.", nameof(draft));

        if (draft.ItemId is null && string.IsNullOrWhiteSpace(draft.Description))
            throw new ArgumentException("A line without an item needs a description.", nameof(draft));

        LineNumber = lineNumber;
        ItemId = draft.ItemId;
        Description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim();
        Quantity = draft.Quantity;
        UnitPrice = draft.UnitPrice;
        DiscountType = draft.DiscountType;
        DiscountValue = draft.DiscountValue;
        DiscountRuleSetId = draft.DiscountRuleSet?.Id;
        LineDiscountAmount = pricing.LineDiscount;
        LineDiscountRuleId = pricing.LineDiscountRuleId;
        ItemDiscountAmount = pricing.ItemDiscount;
        ItemDiscountRuleId = pricing.ItemDiscountRuleId;
        InvoiceDiscountAmount = pricing.InvoiceDiscount;
        InvoiceDiscountRuleId = pricing.InvoiceDiscountRuleId;
        DiscountAmount = pricing.TotalDiscount;
        NetAmount = pricing.Net;
        TaxableAmount = pricing.Taxable;
        TaxCodeId = draft.Tax?.TaxCodeId;
        TaxGroupId = draft.Tax?.TaxGroupId;
        TaxAmount = pricing.Tax;
    }

    /// <summary>Whether re-pricing the line now gives exactly what it was drafted at.</summary>
    public bool IsPricedAs(InvoiceLinePricing pricing) =>
        pricing.LineDiscount == LineDiscountAmount && pricing.LineDiscountRuleId == LineDiscountRuleId
        && pricing.ItemDiscount == ItemDiscountAmount && pricing.ItemDiscountRuleId == ItemDiscountRuleId
        && pricing.InvoiceDiscount == InvoiceDiscountAmount && pricing.InvoiceDiscountRuleId == InvoiceDiscountRuleId
        && pricing.Net == NetAmount && pricing.Taxable == TaxableAmount && pricing.Tax == TaxAmount;

    /// <summary>
    /// The manual line discount to key when only <paramref name="quantity"/> of this line is carried onto
    /// the next document. A percentage carries as it is; a fixed amount was agreed for the whole line, so a
    /// part-quantity carries its proportional share -- carrying it whole would give every partial
    /// delivery's invoice the full discount again.
    /// </summary>
    /// <param name="rounding">The line rounding rule the share is rounded by (spec §94); null keeps the built-in 4 dp half-even.</param>
    public decimal DiscountValueFor(decimal quantity, RoundingRule? rounding = null)
    {
        if (quantity <= 0 || quantity > Quantity)
            throw new ArgumentOutOfRangeException(nameof(quantity), $"Quantity must be between 0 and the line's {Quantity}.");

        if (DiscountType != InvoiceDiscountType.FixedAmount || quantity == Quantity)
            return DiscountValue;

        var share = DiscountValue * quantity / Quantity;
        return rounding is null ? Math.Round(share, 4) : rounding.Round(share);
    }

    /// <summary>
    /// Whether <paramref name="carried"/> -- the same line re-priced on the next document for
    /// <paramref name="quantity"/> of it -- charges what this line charged for that share, to within one
    /// cent on net and on tax. The cent absorbs rounding when a part-quantity's share of a document-level
    /// discount is re-allocated; anything more is a real price change (a tier no longer reached, a rule
    /// that expired, a tax rate that moved) that must not reach the customer unannounced.
    /// </summary>
    public bool CarriesOverTo(PricedSalesLine carried, decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(carried);

        var share = quantity / Quantity;
        var expectedNet = Math.Round(NetAmount * share, 4);
        var expectedTax = Math.Round(TaxAmount * share, 4);

        return carried.Quantity == quantity
            && Math.Abs(carried.NetAmount - expectedNet) <= CarryOverTolerance
            && Math.Abs(carried.TaxAmount - expectedTax) <= CarryOverTolerance;
    }

    public const decimal CarryOverTolerance = 0.01m;
}
