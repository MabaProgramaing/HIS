using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A purchasable/stocked pack of a <see cref="MedicationConcept"/> -- brand, manufacturer, pack size,
/// barcode (spec §5.2). <see cref="InventoryItemId"/> is the single link to the enterprise Inventory
/// item master: pharmacy never stores a quantity here, so there is no second on-hand balance to
/// diverge from the ledger (spec §2, §8).
/// </summary>
public sealed class MedicationProduct : AuditableEntity
{
    public Guid MedicationConceptId { get; private set; }

    public string Code { get; private set; } = null!;

    public string BrandNameEn { get; private set; } = null!;

    public string? BrandNameAr { get; private set; }

    /// <summary>Inventory manufacturer master (spec §5.2); procurement/supplier data stays owned by Inventory.</summary>
    public Guid? ManufacturerId { get; private set; }

    /// <summary>The Inventory item whose lots, expiry and on-hand quantity this product is dispensed from.</summary>
    public Guid InventoryItemId { get; private set; }

    /// <summary>How many dispensing units one purchased pack contains, e.g. 20 capsules per box (spec §5.2).</summary>
    public decimal UnitsPerPackage { get; private set; }

    /// <summary>Inventory unit of measure for a whole pack.</summary>
    public Guid? PackageUnitOfMeasureId { get; private set; }

    /// <summary>Inventory unit of measure the pharmacy dispenses in; conversion to packs uses <see cref="UnitsPerPackage"/>.</summary>
    public Guid? DispensingUnitOfMeasureId { get; private set; }

    public string? Barcode { get; private set; }

    /// <summary>External trade identifier (GTIN/NDC-like) where the hospital maintains one (spec §5.2).</summary>
    public string? GlobalTradeItemNumber { get; private set; }

    public string? ManufacturerProductCode { get; private set; }

    /// <summary>The product dispensed by default for its concept when nothing else constrains the choice.</summary>
    public bool IsPreferred { get; private set; }

    /// <summary>Products sharing a group code are interchangeable without a therapeutic decision (spec §5.2, §40).</summary>
    public string? SubstitutionGroupCode { get; private set; }

    public string? MarketAuthorizationNumber { get; private set; }

    public DateOnly? MarketAuthorizationExpiry { get; private set; }

    public bool IsActive { get; private set; }

    private MedicationProduct()
    {
    }

    public static MedicationProduct Create(
        Guid medicationConceptId,
        string code,
        string brandNameEn,
        Guid inventoryItemId,
        decimal unitsPerPackage,
        string? brandNameAr = null,
        Guid? manufacturerId = null,
        Guid? packageUnitOfMeasureId = null,
        Guid? dispensingUnitOfMeasureId = null,
        string? barcode = null,
        string? globalTradeItemNumber = null,
        string? manufacturerProductCode = null,
        bool isPreferred = false,
        string? substitutionGroupCode = null,
        string? marketAuthorizationNumber = null,
        DateOnly? marketAuthorizationExpiry = null)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication concept is required.", nameof(medicationConceptId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        var product = new MedicationProduct
        {
            MedicationConceptId = medicationConceptId,
            Code = code.Trim().ToUpperInvariant(),
            IsActive = true,
        };

        product.Apply(
            brandNameEn, brandNameAr, inventoryItemId, unitsPerPackage, manufacturerId,
            packageUnitOfMeasureId, dispensingUnitOfMeasureId, barcode, globalTradeItemNumber,
            manufacturerProductCode, isPreferred, substitutionGroupCode,
            marketAuthorizationNumber, marketAuthorizationExpiry);

        return product;
    }

    public void Update(
        string brandNameEn,
        string? brandNameAr,
        Guid inventoryItemId,
        decimal unitsPerPackage,
        Guid? manufacturerId,
        Guid? packageUnitOfMeasureId,
        Guid? dispensingUnitOfMeasureId,
        string? barcode,
        string? globalTradeItemNumber,
        string? manufacturerProductCode,
        bool isPreferred,
        string? substitutionGroupCode,
        string? marketAuthorizationNumber,
        DateOnly? marketAuthorizationExpiry) =>
        Apply(
            brandNameEn, brandNameAr, inventoryItemId, unitsPerPackage, manufacturerId,
            packageUnitOfMeasureId, dispensingUnitOfMeasureId, barcode, globalTradeItemNumber,
            manufacturerProductCode, isPreferred, substitutionGroupCode,
            marketAuthorizationNumber, marketAuthorizationExpiry);

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Converts a quantity expressed in dispensing units into whole and fractional packs.</summary>
    public decimal PackagesFor(decimal dispensingUnits) =>
        UnitsPerPackage <= 0 ? dispensingUnits : dispensingUnits / UnitsPerPackage;

    private void Apply(
        string brandNameEn, string? brandNameAr, Guid inventoryItemId, decimal unitsPerPackage,
        Guid? manufacturerId, Guid? packageUnitOfMeasureId, Guid? dispensingUnitOfMeasureId,
        string? barcode, string? globalTradeItemNumber, string? manufacturerProductCode,
        bool isPreferred, string? substitutionGroupCode, string? marketAuthorizationNumber,
        DateOnly? marketAuthorizationExpiry)
    {
        if (string.IsNullOrWhiteSpace(brandNameEn))
            throw new ArgumentException("Brand name is required.", nameof(brandNameEn));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An Inventory item is required -- a product with no stock item cannot be dispensed.", nameof(inventoryItemId));

        if (unitsPerPackage <= 0)
            throw new ArgumentException("Units per package must be greater than zero.", nameof(unitsPerPackage));

        BrandNameEn = brandNameEn.Trim();
        BrandNameAr = Trimmed(brandNameAr);
        InventoryItemId = inventoryItemId;
        UnitsPerPackage = unitsPerPackage;
        ManufacturerId = manufacturerId;
        PackageUnitOfMeasureId = packageUnitOfMeasureId;
        DispensingUnitOfMeasureId = dispensingUnitOfMeasureId;
        Barcode = Trimmed(barcode);
        GlobalTradeItemNumber = Trimmed(globalTradeItemNumber);
        ManufacturerProductCode = Trimmed(manufacturerProductCode);
        IsPreferred = isPreferred;
        SubstitutionGroupCode = Trimmed(substitutionGroupCode)?.ToUpperInvariant();
        MarketAuthorizationNumber = Trimmed(marketAuthorizationNumber);
        MarketAuthorizationExpiry = marketAuthorizationExpiry;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
