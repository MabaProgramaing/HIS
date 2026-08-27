using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Purpose a unit conversion applies to (spec §7.2).</summary>
public enum UnitConversionType
{
    Purchase = 1,
    Issue = 2,
    Dispensing = 3,
}

/// <summary>
/// A defined conversion for an item between two units of measure (spec §7.2): 1 <see cref="FromUomId"/>
/// equals <see cref="Factor"/> of <see cref="ToUomId"/>. Replaces the bare <see cref="Item.UnitsPerCarton"/>
/// scalar for items that transact in more than one packaging level. Effective-dated; once ledger
/// transactions exist for the item the factor is frozen (guarded in the application layer) to keep
/// historical quantity math reproducible.
/// </summary>
public sealed class ItemUnitConversion : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public Guid FromUomId { get; private set; }

    public Guid ToUomId { get; private set; }

    public decimal Factor { get; private set; }

    public UnitConversionType ConversionType { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public bool IsActive { get; private set; }

    private ItemUnitConversion()
    {
    }

    public static ItemUnitConversion Create(
        Guid itemId, Guid fromUomId, Guid toUomId, decimal factor,
        UnitConversionType conversionType, DateOnly effectiveDate)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (fromUomId == Guid.Empty || toUomId == Guid.Empty)
            throw new ArgumentException("Both units of measure are required.");

        if (fromUomId == toUomId)
            throw new ArgumentException("A conversion must be between two different units.", nameof(toUomId));

        if (factor <= 0)
            throw new ArgumentException("Conversion factor must be positive.", nameof(factor));

        return new ItemUnitConversion
        {
            ItemId = itemId,
            FromUomId = fromUomId,
            ToUomId = toUomId,
            Factor = factor,
            ConversionType = conversionType,
            EffectiveDate = effectiveDate,
            IsActive = true,
        };
    }

    public void Deactivate() => IsActive = false;

    /// <summary>Converts a quantity expressed in <see cref="FromUomId"/> to <see cref="ToUomId"/>.</summary>
    public decimal Convert(decimal quantityInFromUom) => quantityInFromUom * Factor;
}
