using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

public sealed class Item : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public string? Description { get; private set; }

    public string? Barcode { get; private set; }

    /// <summary>
    /// The manufacturer's Global Trade Item Number, held in its normalised 14-digit form (spec §26).
    ///
    /// Distinct from <see cref="Barcode"/> on purpose. Barcode is whatever string somebody typed — a
    /// hospital-printed label, a carton code, a supplier reference — and is matched literally. A GTIN
    /// is a specific, check-digit-verified GS1 key that identifies the product globally, and it is
    /// what a GS1 DataMatrix actually carries in AI 01. Holding both in one field meant a catalogue
    /// import and a unit scan of the same product could fail to recognise each other, because one
    /// carries thirteen digits and the other fourteen.
    /// </summary>
    public string? Gtin { get; private set; }

    /// <summary>
    /// The static half of a Unique Device Identifier — the Device Identifier, which names the model
    /// (spec §35). Under GS1 this is the GTIN; under HIBCC and ISBT 128 it is not, which is why it is
    /// stored separately rather than assumed to equal <see cref="Gtin"/>.
    ///
    /// The dynamic half — the Production Identifier: lot, serial, expiry — is deliberately <b>not</b>
    /// here, because it varies per unit on the shelf. It lives on <see cref="StockLot"/> and
    /// <see cref="StockSerial"/>; which parts of it this item must carry is
    /// <see cref="RequiredProductionIdentifiers"/>.
    /// </summary>
    public string? UdiDeviceIdentifier { get; private set; }

    /// <summary>Who issued the UDI. Without it the identifier cannot be decoded — see <see cref="Inventory.UdiIssuingAgency"/>.</summary>
    public UdiIssuingAgency? UdiIssuingAgency { get; private set; }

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

    /// <summary>
    /// Whether this item is a regulated device, for which a UDI is a legal labelling requirement
    /// rather than a convenience.
    /// </summary>
    public bool IsRegulatedDevice => Type is ItemType.Implant or ItemType.DeviceAsset;

    /// <summary>
    /// Which parts of the UDI Production Identifier this item must carry, derived from the tracking
    /// flags rather than stored again. Deriving it is the point: a device whose UDI promises a lot
    /// number while the item is not lot-tracked is a contradiction the database should not be able to
    /// hold.
    /// </summary>
    public UdiProductionIdentifiers RequiredProductionIdentifiers =>
        (LotTrackingRequired ? UdiProductionIdentifiers.LotNumber : UdiProductionIdentifiers.None)
        | (ExpiryTrackingRequired ? UdiProductionIdentifiers.ExpiryDate : UdiProductionIdentifiers.None)
        | (SerialTrackingRequired ? UdiProductionIdentifiers.SerialNumber : UdiProductionIdentifiers.None);

    /// <summary>
    /// Sets the global identifiers. Separate from <see cref="Update"/> because these are catalogue
    /// facts owned by whoever maintains supplier data, not by whoever renames an item — and because
    /// they are validated, which the free-text fields are not.
    ///
    /// A GTIN that fails its check digit is refused outright. Accepting it would defeat the only
    /// purpose a check digit has, and the resulting record scans as nothing for the rest of its life
    /// without ever looking wrong on screen.
    /// </summary>
    public void SetGlobalIdentifiers(
        string? gtin,
        string? udiDeviceIdentifier = null,
        UdiIssuingAgency? udiIssuingAgency = null)
    {
        if (string.IsNullOrWhiteSpace(gtin))
        {
            Gtin = null;
        }
        else
        {
            Gtin = Gs1CheckDigit.NormaliseGtin(gtin)
                ?? throw new ArgumentException(
                    $"'{gtin.Trim()}' is not a valid GTIN: 8, 12, 13 or 14 digits ending in a GS1 check digit.",
                    nameof(gtin));
        }

        var deviceIdentifier = string.IsNullOrWhiteSpace(udiDeviceIdentifier) ? null : udiDeviceIdentifier.Trim();

        // An agency with no identifier says nothing; an identifier with no agency cannot be decoded.
        // Either half on its own is a record that looks populated and is not usable.
        if (deviceIdentifier is null != udiIssuingAgency is null)
        {
            throw new ArgumentException(
                "A UDI device identifier and its issuing agency are set together or not at all.",
                nameof(udiDeviceIdentifier));
        }

        UdiDeviceIdentifier = deviceIdentifier;
        UdiIssuingAgency = udiIssuingAgency;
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
