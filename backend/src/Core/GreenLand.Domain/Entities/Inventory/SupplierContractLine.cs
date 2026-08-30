using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// One item's price under a contract, for one effective window (spec §27.2). A repricing closes this
/// line and opens a successor rather than overwriting the price, so the row is effectively immutable
/// once its window has passed.
/// </summary>
public sealed class SupplierContractLine : AuditableEntity
{
    private readonly List<SupplierContractVolumeBreak> _volumeBreaks = [];

    public Guid SupplierContractId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal ContractPrice { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    /// <summary>Null while the line is open-ended; set when a repricing closes it.</summary>
    public DateOnly? EffectiveTo { get; private set; }

    public decimal? MinimumOrderQuantity { get; private set; }

    /// <summary>
    /// An item the supplier may deliver in place of the contracted one (spec §27.2, "contracted
    /// item/substitute constraints"). Null means no substitution is permitted under this line.
    /// </summary>
    public Guid? SubstituteItemId { get; private set; }

    public IReadOnlyCollection<SupplierContractVolumeBreak> VolumeBreaks => _volumeBreaks.AsReadOnly();

    private SupplierContractLine()
    {
    }

    internal static SupplierContractLine Create(
        Guid supplierContractId,
        Guid itemId,
        decimal contractPrice,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        decimal? minimumOrderQuantity,
        Guid? substituteItemId)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (contractPrice < 0)
            throw new ArgumentOutOfRangeException(nameof(contractPrice), "A contract price cannot be negative.");

        if (effectiveTo is { } to && to < effectiveFrom)
            throw new ArgumentException("The price ends before it starts.", nameof(effectiveTo));

        if (minimumOrderQuantity is { } moq && moq <= 0)
            throw new ArgumentOutOfRangeException(nameof(minimumOrderQuantity), "A minimum order quantity must be positive.");

        return new SupplierContractLine
        {
            SupplierContractId = supplierContractId,
            ItemId = itemId,
            ContractPrice = contractPrice,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            MinimumOrderQuantity = minimumOrderQuantity,
            SubstituteItemId = substituteItemId,
        };
    }

    /// <summary>
    /// Adds a volume break: at or above <paramref name="minimumQuantity"/>, the price becomes
    /// <paramref name="price"/> (spec §27.2).
    /// </summary>
    public SupplierContractVolumeBreak AddVolumeBreak(decimal minimumQuantity, decimal price)
    {
        if (minimumQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(minimumQuantity), "A volume break threshold must be positive.");

        if (price < 0)
            throw new ArgumentOutOfRangeException(nameof(price), "A volume break price cannot be negative.");

        if (_volumeBreaks.Any(b => b.MinimumQuantity == minimumQuantity))
            throw new InvalidOperationException("This line already has a volume break at that quantity.");

        var vb = SupplierContractVolumeBreak.Create(Id, minimumQuantity, price);
        _volumeBreaks.Add(vb);
        return vb;
    }

    /// <summary>Closes the line so a successor can take over from the next day.</summary>
    internal void CloseOn(DateOnly lastEffectiveDate)
    {
        if (lastEffectiveDate < EffectiveFrom)
            throw new ArgumentException("A price cannot be closed before it started.", nameof(lastEffectiveDate));

        EffectiveTo = lastEffectiveDate;
    }

    public bool IsInForceOn(DateOnly date) =>
        date >= EffectiveFrom && (EffectiveTo is null || date <= EffectiveTo.Value);

    /// <summary>
    /// The price for a quantity, taking the best volume break the quantity qualifies for. Breaks are
    /// thresholds, not bands: ordering more than the highest threshold still gets that price.
    /// </summary>
    public decimal PriceForQuantity(decimal quantity)
    {
        var applicable = _volumeBreaks
            .Where(b => quantity >= b.MinimumQuantity)
            .OrderByDescending(b => b.MinimumQuantity)
            .FirstOrDefault();

        return applicable?.Price ?? ContractPrice;
    }
}

/// <summary>
/// A quantity threshold at which a contract line's price drops (spec §27.2, "volume price breaks").
/// </summary>
public sealed class SupplierContractVolumeBreak : AuditableEntity
{
    public Guid SupplierContractLineId { get; private set; }

    /// <summary>Order at least this much to earn <see cref="Price"/>.</summary>
    public decimal MinimumQuantity { get; private set; }

    public decimal Price { get; private set; }

    private SupplierContractVolumeBreak()
    {
    }

    internal static SupplierContractVolumeBreak Create(Guid lineId, decimal minimumQuantity, decimal price) =>
        new()
        {
            SupplierContractLineId = lineId,
            MinimumQuantity = minimumQuantity,
            Price = price,
        };
}
