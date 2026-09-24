using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One charged line of a <see cref="SalesInvoice"/> (spec §16). <see cref="ItemId"/> names the
/// Inventory item when the line sells one; a service charge has no item and is identified by its
/// <see cref="Description"/> instead. Amounts are fixed when the invoice is priced -- a Draft is replaced
/// by cancelling it, not edited -- so what the customer was shown is what posts.
///
/// <see cref="DiscountType"/>/<see cref="DiscountValue"/> is the manual line discount as keyed and
/// <see cref="DiscountRuleSetId"/> a discount picked for the line instead; the three stage amounts are
/// what the Discount Engine (<see cref="InvoicePricing"/>) actually applied, each with the rule behind it.</summary>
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

    public Guid? DiscountRuleSetId { get; private set; }

    public decimal LineDiscountAmount { get; private set; }

    public Guid? LineDiscountRuleId { get; private set; }

    public decimal ItemDiscountAmount { get; private set; }

    public Guid? ItemDiscountRuleId { get; private set; }

    /// <summary>This line's share of the invoice-level discount.</summary>
    public decimal InvoiceDiscountAmount { get; private set; }

    public Guid? InvoiceDiscountRuleId { get; private set; }

    /// <summary>All three stages together.</summary>
    public decimal DiscountAmount { get; private set; }

    public decimal NetAmount { get; private set; }

    /// <summary>What tax was charged on: <see cref="NetAmount"/>, or the gross when the calculation order
    /// taxes before discount.</summary>
    public decimal TaxableAmount { get; private set; }

    public Guid RevenueAccountId { get; private set; }

    public Guid? TaxCodeId { get; private set; }

    public Guid? TaxGroupId { get; private set; }

    public decimal TaxAmount { get; private set; }

    public decimal GrossAmount => NetAmount + DiscountAmount;

    public decimal LineTotal => NetAmount + TaxAmount;

    private SalesInvoiceLine()
    {
    }

    internal static SalesInvoiceLine Create(int lineNumber, InvoiceLineDraft draft, Guid revenueAccountId, InvoiceLinePricing pricing)
    {
        if (draft.ItemId == Guid.Empty)
            throw new ArgumentException("Item cannot be an empty id.", nameof(draft));

        if (draft.ItemId is null && string.IsNullOrWhiteSpace(draft.Description))
            throw new ArgumentException("A line without an item needs a description.", nameof(draft));

        if (revenueAccountId == Guid.Empty)
            throw new ArgumentException("Revenue account is required.", nameof(revenueAccountId));

        return new SalesInvoiceLine
        {
            LineNumber = lineNumber,
            ItemId = draft.ItemId,
            Description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim(),
            Quantity = draft.Quantity,
            UnitPrice = draft.UnitPrice,
            DiscountType = draft.DiscountType,
            DiscountValue = draft.DiscountValue,
            DiscountRuleSetId = draft.DiscountRuleSet?.Id,
            LineDiscountAmount = pricing.LineDiscount,
            LineDiscountRuleId = pricing.LineDiscountRuleId,
            ItemDiscountAmount = pricing.ItemDiscount,
            ItemDiscountRuleId = pricing.ItemDiscountRuleId,
            InvoiceDiscountAmount = pricing.InvoiceDiscount,
            InvoiceDiscountRuleId = pricing.InvoiceDiscountRuleId,
            DiscountAmount = pricing.TotalDiscount,
            NetAmount = pricing.Net,
            TaxableAmount = pricing.Taxable,
            RevenueAccountId = revenueAccountId,
            TaxCodeId = draft.Tax?.TaxCodeId,
            TaxGroupId = draft.Tax?.TaxGroupId,
            TaxAmount = pricing.Tax,
        };
    }

    internal void AssignToInvoice(Guid salesInvoiceId) => SalesInvoiceId = salesInvoiceId;

    /// <summary>Whether re-pricing the line now gives exactly what it was drafted at.</summary>
    public bool IsPricedAs(InvoiceLinePricing pricing) =>
        pricing.LineDiscount == LineDiscountAmount && pricing.LineDiscountRuleId == LineDiscountRuleId
        && pricing.ItemDiscount == ItemDiscountAmount && pricing.ItemDiscountRuleId == ItemDiscountRuleId
        && pricing.InvoiceDiscount == InvoiceDiscountAmount && pricing.InvoiceDiscountRuleId == InvoiceDiscountRuleId
        && pricing.Net == NetAmount && pricing.Taxable == TaxableAmount && pricing.Tax == TaxAmount;
}
