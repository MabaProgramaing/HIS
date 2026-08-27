using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class Item : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public string? Description { get; private set; }

    public string? Barcode { get; private set; }

    public Guid CategoryId { get; private set; }

    public Guid BaseUomId { get; private set; }

    public bool LotTrackingRequired { get; private set; }

    public bool ExpiryTrackingRequired { get; private set; }

    /// <summary>Every unit is tracked by a unique serial number — implants, high-value devices (spec §7.1, §35).</summary>
    public bool SerialTrackingRequired { get; private set; }

    /// <summary>Manufacturer/brand reference (spec §7.1). Set via <see cref="SetManufacturer"/>.</summary>
    public Guid? ManufacturerId { get; private set; }

    /// <summary>Classification driving clinical/non-clinical handling and reporting (spec §7.1).</summary>
    public ItemType Type { get; private set; }

    public decimal? MinQuantity { get; private set; }

    /// <summary>
    /// Conversion factor for entering PO/receipt line quantities "by carton" instead of in
    /// BaseUomId directly (e.g. 1 carton = 24 each). Null means the item has no defined carton
    /// packaging -- callers must reject a carton-based quantity for such an item rather than
    /// guessing a factor.
    /// </summary>
    public decimal? UnitsPerCarton { get; private set; }

    public bool IsActive { get; private set; }

    private readonly List<ItemTag> _tags = [];

    /// <summary>
    /// Optional, multi-value labels for search/filter (e.g. "Cold Chain", "High Value") -- distinct
    /// from and independent of the mandatory <see cref="CategoryId"/> classification. Requires Tags
    /// to be explicitly loaded/included by the caller.
    /// </summary>
    public IReadOnlyCollection<ItemTag> Tags => _tags;

    private Item()
    {
    }

    public static Item Create(
        string code,
        string name,
        Guid categoryId,
        Guid baseUomId,
        string? arabicName = null,
        string? description = null,
        bool lotTrackingRequired = false,
        bool expiryTrackingRequired = false,
        decimal? minQuantity = null,
        string? barcode = null,
        decimal? unitsPerCarton = null,
        bool serialTrackingRequired = false,
        ItemType type = ItemType.Consumable)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Item code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Item name is required.", nameof(name));

        if (categoryId == Guid.Empty)
            throw new ArgumentException("Item category is required.", nameof(categoryId));

        if (baseUomId == Guid.Empty)
            throw new ArgumentException("Item base UOM is required.", nameof(baseUomId));

        if (minQuantity is < 0)
            throw new ArgumentException("Item minimum quantity cannot be negative.", nameof(minQuantity));

        if (unitsPerCarton is <= 0)
            throw new ArgumentException("Item units per carton must be positive.", nameof(unitsPerCarton));

        return new Item
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim(),
            CategoryId = categoryId,
            BaseUomId = baseUomId,
            LotTrackingRequired = lotTrackingRequired,
            ExpiryTrackingRequired = expiryTrackingRequired,
            SerialTrackingRequired = serialTrackingRequired,
            Type = type,
            MinQuantity = minQuantity,
            UnitsPerCarton = unitsPerCarton,
            IsActive = true
        };
    }

    public void Update(
        string name,
        Guid categoryId,
        Guid baseUomId,
        string? arabicName,
        string? description,
        bool lotTrackingRequired,
        bool expiryTrackingRequired,
        decimal? minQuantity,
        string? barcode,
        decimal? unitsPerCarton,
        bool serialTrackingRequired = false,
        ItemType? type = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Item name is required.", nameof(name));

        if (categoryId == Guid.Empty)
            throw new ArgumentException("Item category is required.", nameof(categoryId));

        if (baseUomId == Guid.Empty)
            throw new ArgumentException("Item base UOM is required.", nameof(baseUomId));

        if (minQuantity is < 0)
            throw new ArgumentException("Item minimum quantity cannot be negative.", nameof(minQuantity));

        if (unitsPerCarton is <= 0)
            throw new ArgumentException("Item units per carton must be positive.", nameof(unitsPerCarton));

        Name = name.Trim();
        CategoryId = categoryId;
        BaseUomId = baseUomId;
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Barcode = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();
        LotTrackingRequired = lotTrackingRequired;
        ExpiryTrackingRequired = expiryTrackingRequired;
        SerialTrackingRequired = serialTrackingRequired;
        if (type.HasValue)
            Type = type.Value;
        MinQuantity = minQuantity;
        UnitsPerCarton = unitsPerCarton;
    }

    public void SetManufacturer(Guid? manufacturerId) => ManufacturerId = manufacturerId;

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>
    /// Attaches a tag to this item. Re-attaching an already-attached tag is a no-op rather than an
    /// error -- a tag is purely a labeling aid, and treating a duplicate attach as a failure would
    /// be unnecessarily strict for that use case.
    /// </summary>
    public void AddTag(ItemTag tag)
    {
        if (_tags.All(t => t.Id != tag.Id))
            _tags.Add(tag);
    }

    public void RemoveTag(Guid tagId) => _tags.RemoveAll(t => t.Id == tagId);
}
