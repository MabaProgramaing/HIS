using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// One rule within a <see cref="DiscountRuleSet"/>: a fixed amount or percentage off, at one
/// <see cref="DiscountStage"/>, optionally only for one item or item category (spec §42 Item-Level
/// Discount) and only from a breakpoint -- <see cref="MinimumQuantity"/> on a line for quantity tiers,
/// <see cref="MinimumAmount"/> on the invoice for volume tiers. A tiered discount is several rules in the
/// same set with rising breakpoints; the highest one reached wins (see <see cref="InvoicePricing"/>), the
/// same way <see cref="PriceListLine.MinimumQuantity"/> tiers resolve.
/// </summary>
public sealed class DiscountRule : AuditableEntity
{
    public Guid DiscountRuleSetId { get; private set; }

    public int SortOrder { get; private set; }

    public DiscountStage Stage { get; private set; }

    public InvoiceDiscountType ValueType { get; private set; }

    public decimal Value { get; private set; }

    public Guid? ItemId { get; private set; }

    public Guid? ItemCategoryId { get; private set; }

    public decimal MinimumQuantity { get; private set; }

    public decimal MinimumAmount { get; private set; }

    /// <summary>An item-specific rule outranks a category rule, and both outrank any party scope on the set.</summary>
    public int Specificity => (ItemId is null ? 0 : 32) + (ItemCategoryId is null ? 0 : 16);

    /// <summary>The tier this rule represents, so a higher tier reached beats a lower one.</summary>
    public decimal Breakpoint => Stage == DiscountStage.Invoice ? MinimumAmount : MinimumQuantity;

    private DiscountRule()
    {
    }

    internal static DiscountRule Create(
        int sortOrder,
        DiscountStage stage,
        InvoiceDiscountType valueType,
        decimal value,
        Guid? itemId,
        Guid? itemCategoryId,
        decimal minimumQuantity,
        decimal minimumAmount)
    {
        if (!Enum.IsDefined(stage) || !Enum.IsDefined(valueType))
            throw new ArgumentException("Discount stage and value type must be recognized values.", nameof(stage));

        if (value <= 0)
            throw new ArgumentOutOfRangeException(nameof(value), "A discount rule's value must be greater than zero.");

        if (valueType == InvoiceDiscountType.Percentage && value >= 100)
            throw new ArgumentOutOfRangeException(nameof(value), "A percentage discount rule must be less than 100.");

        if (itemId == Guid.Empty || itemCategoryId == Guid.Empty)
            throw new ArgumentException("Item and item category cannot be empty ids.", nameof(itemId));

        if (itemId is not null && itemCategoryId is not null)
            throw new ArgumentException("A rule names an item or an item category, not both -- the item already determines its category.", nameof(itemCategoryId));

        if (minimumQuantity < 0 || minimumAmount < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumQuantity), "Breakpoints cannot be negative.");

        switch (stage)
        {
            case DiscountStage.Item when itemId is null && itemCategoryId is null:
                throw new ArgumentException("An Item-stage rule must name the item or item category it discounts.", nameof(itemId));
            case DiscountStage.Invoice when itemId is not null || itemCategoryId is not null || minimumQuantity > 0:
                throw new ArgumentException("An Invoice-stage rule applies to the whole invoice, so it cannot be limited to an item or a line quantity.", nameof(stage));
            case DiscountStage.Line or DiscountStage.Item when minimumAmount > 0:
                throw new ArgumentException("A minimum invoice amount only applies to Invoice-stage rules; use a minimum quantity for a line.", nameof(minimumAmount));
        }

        return new DiscountRule
        {
            SortOrder = sortOrder,
            Stage = stage,
            ValueType = valueType,
            Value = value,
            ItemId = itemId,
            ItemCategoryId = itemCategoryId,
            MinimumQuantity = minimumQuantity,
            MinimumAmount = minimumAmount,
        };
    }

    internal void AssignToRuleSet(Guid discountRuleSetId) => DiscountRuleSetId = discountRuleSetId;

    public bool MatchesLine(Guid? itemId, Guid? itemCategoryId, decimal quantity) =>
        Stage != DiscountStage.Invoice
        && (ItemId is null || ItemId == itemId)
        && (ItemCategoryId is null || ItemCategoryId == itemCategoryId)
        && quantity >= MinimumQuantity;

    /// <param name="exchangeRate">The invoice's rate to the base currency: the minimum is configured in base currency.</param>
    public bool MatchesInvoice(decimal invoiceAmount, decimal exchangeRate = 1m) =>
        Stage == DiscountStage.Invoice && invoiceAmount * exchangeRate >= MinimumAmount;

    /// <summary>Rounded by the configured rule (spec §94) -- by default to the 4 decimals money is stored at, so the
    /// computed discount is the persisted one.</summary>
    /// <param name="exchangeRate">The document's rate to the base currency. A fixed amount is configured in the base currency
    /// (spec §44), so a foreign-currency document gets its equivalent, not the same number of foreign units.</param>
    public decimal DiscountOn(decimal amount, RoundingRule? rounding = null, decimal exchangeRate = 1m) =>
        ValueType == InvoiceDiscountType.Percentage
            ? (rounding ?? RoundingRules.Default.Line).Round(amount * Value / 100m)
            : exchangeRate == 1m ? Value : (rounding ?? RoundingRules.Default.Line).Round(Value / exchangeRate);
}
