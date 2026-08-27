using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>One priced tier for one item within a <see cref="PriceList"/> (spec §17-18 Sales Pricing /
/// Price Lists) -- <see cref="MinimumQuantity"/> supports Tier/Quantity Pricing (a larger order
/// qualifying for a lower unit price), and <see cref="EffectiveFrom"/>/<see cref="EffectiveTo"/>
/// support Seasonal/Promotional Pricing. Deliberately no overlap validation between lines for the
/// same item -- <c>GetItemPriceQueryHandler</c>'s own resolution order (highest qualifying minimum
/// quantity, then most recent effective date) is what makes overlapping lines resolve
/// deterministically, the same way it would in a real price list someone built by hand over time.</summary>
public sealed class PriceListLine : AuditableEntity
{
    public Guid PriceListId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Price { get; private set; }

    public decimal MinimumQuantity { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    private PriceListLine()
    {
    }

    internal static PriceListLine Create(Guid itemId, decimal price, decimal minimumQuantity, DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (price <= 0)
            throw new ArgumentOutOfRangeException(nameof(price), "Price must be positive.");

        if (minimumQuantity < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumQuantity), "Minimum quantity cannot be negative.");

        if (effectiveTo is not null && effectiveTo < effectiveFrom)
            throw new ArgumentException("Effective-to date cannot be before the effective-from date.", nameof(effectiveTo));

        return new PriceListLine
        {
            ItemId = itemId,
            Price = price,
            MinimumQuantity = minimumQuantity,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo
        };
    }

    internal void AssignToPriceList(Guid priceListId) => PriceListId = priceListId;

    public bool AppliesTo(Guid itemId, decimal quantity, DateOnly asOfDate) =>
        ItemId == itemId
        && quantity >= MinimumQuantity
        && asOfDate >= EffectiveFrom
        && (EffectiveTo is null || asOfDate <= EffectiveTo);
}
