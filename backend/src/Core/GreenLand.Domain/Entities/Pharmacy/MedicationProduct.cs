using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Inventory;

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

    /// <summary>
    /// The unit a dose is administered in -- mg for a tablet, mL for a vial -- when it differs from the
    /// dispensing unit (spec §5.2, HIS-071). Null means doses are counted in dispensing units.
    /// </summary>
    public Guid? AdministrationUnitOfMeasureId { get; private set; }

    /// <summary>How many administration units one dispensing unit holds, e.g. 500 (mg) per tablet. Required with <see cref="AdministrationUnitOfMeasureId"/>.</summary>
    public decimal? AdministrationUnitsPerDispensingUnit { get; private set; }

    public string? Barcode { get; private set; }

    /// <summary>External trade identifier (GTIN/NDC-like) where the hospital maintains one (spec §5.2).</summary>
    public string? GlobalTradeItemNumber { get; private set; }

    public string? ManufacturerProductCode { get; private set; }

    /// <summary>The product dispensed by default for its concept when nothing else constrains the choice.</summary>
    public bool IsPreferred { get; private set; }

    /// <summary>
    /// Whether this product may ever go back on the shelf once it has left it (spec §28; HIS-093).
    /// True for nearly everything; false for the ones a hospital has decided it will never restock,
    /// whatever they look like coming back.
    /// </summary>
    public bool IsReturnable { get; private set; } = true;

    /// <summary>Products in the same <see cref="MedicationSubstitutionGroup"/> are interchangeable without a therapeutic decision (spec §5.2, §40).</summary>
    public Guid? SubstitutionGroupId { get; private set; }

    public string? MarketAuthorizationNumber { get; private set; }

    public DateOnly? MarketAuthorizationExpiry { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>
    /// How far a supplying store may deviate from this product when it fills a pharmacy request
    /// (spec §11; HIS-076). Distinct from <see cref="SubstitutionGroupId"/>, which says what is
    /// interchangeable at the point of dispensing: this says what the store may put in the box.
    /// </summary>
    public SubstitutionAcceptability SubstitutionAcceptability { get; private set; } = SubstitutionAcceptability.AnyEquivalent;

    /// <summary>How hard a replenishment request for this product presses (spec §11; HIS-076). A live shortage can raise it further for one request.</summary>
    public SupplyPriority SupplyPriority { get; private set; } = SupplyPriority.Routine;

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
        Guid? substitutionGroupId = null,
        string? marketAuthorizationNumber = null,
        DateOnly? marketAuthorizationExpiry = null,
        Guid? administrationUnitOfMeasureId = null,
        decimal? administrationUnitsPerDispensingUnit = null)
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
            manufacturerProductCode, isPreferred, substitutionGroupId,
            marketAuthorizationNumber, marketAuthorizationExpiry,
            administrationUnitOfMeasureId, administrationUnitsPerDispensingUnit);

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
        Guid? substitutionGroupId,
        string? marketAuthorizationNumber,
        DateOnly? marketAuthorizationExpiry,
        Guid? administrationUnitOfMeasureId = null,
        decimal? administrationUnitsPerDispensingUnit = null) =>
        Apply(
            brandNameEn, brandNameAr, inventoryItemId, unitsPerPackage, manufacturerId,
            packageUnitOfMeasureId, dispensingUnitOfMeasureId, barcode, globalTradeItemNumber,
            manufacturerProductCode, isPreferred, substitutionGroupId,
            marketAuthorizationNumber, marketAuthorizationExpiry,
            administrationUnitOfMeasureId, administrationUnitsPerDispensingUnit);

    /// <summary>Enterprise default for the concept, set or cleared without touching the rest of the product.</summary>
    public void SetPreferred(bool isPreferred) => IsPreferred = isPreferred;

    /// <summary>Whether this product may be restocked from a return (HIS-093).</summary>
    public void SetReturnable(bool isReturnable) => IsReturnable = isReturnable;

    /// <summary>The supply rules the pharmacy attaches to every requisition line for this product (HIS-076).</summary>
    public void SetSupplyConstraints(SubstitutionAcceptability substitutionAcceptability, SupplyPriority supplyPriority)
    {
        SubstitutionAcceptability = substitutionAcceptability;
        SupplyPriority = supplyPriority;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Converts a quantity expressed in dispensing units into whole and fractional packs.</summary>
    public decimal PackagesFor(decimal dispensingUnits) =>
        UnitsPerPackage <= 0 ? dispensingUnits : dispensingUnits / UnitsPerPackage;

    /// <summary>Converts a quantity expressed in dispensing units into administration units (doses), when the product defines them.</summary>
    public decimal? AdministrationUnitsFor(decimal dispensingUnits) =>
        AdministrationUnitsPerDispensingUnit is { } perUnit ? dispensingUnits * perUnit : null;

    /// <summary>
    /// The conversions this product declares, as directed edges "1 from = factor to" (spec §5.2
    /// "conversion between package, dispensing and administration units"). The application layer
    /// merges them with the Inventory item's own <c>ItemUnitConversions</c>, which win when both
    /// define the same edge -- the stock unit is Inventory's to define, not the pharmacy's.
    /// </summary>
    public IEnumerable<(Guid FromUomId, Guid ToUomId, decimal Factor)> DeclaredConversions()
    {
        if (PackageUnitOfMeasureId is { } package && DispensingUnitOfMeasureId is { } dispensing && package != dispensing)
            yield return (package, dispensing, UnitsPerPackage);

        if (DispensingUnitOfMeasureId is { } dispensingUnit
            && AdministrationUnitOfMeasureId is { } administration
            && AdministrationUnitsPerDispensingUnit is { } perUnit
            && dispensingUnit != administration)
        {
            yield return (dispensingUnit, administration, perUnit);
        }
    }

    private void Apply(
        string brandNameEn, string? brandNameAr, Guid inventoryItemId, decimal unitsPerPackage,
        Guid? manufacturerId, Guid? packageUnitOfMeasureId, Guid? dispensingUnitOfMeasureId,
        string? barcode, string? globalTradeItemNumber, string? manufacturerProductCode,
        bool isPreferred, Guid? substitutionGroupId, string? marketAuthorizationNumber,
        DateOnly? marketAuthorizationExpiry, Guid? administrationUnitOfMeasureId,
        decimal? administrationUnitsPerDispensingUnit)
    {
        if (string.IsNullOrWhiteSpace(brandNameEn))
            throw new ArgumentException("Brand name is required.", nameof(brandNameEn));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An Inventory item is required -- a product with no stock item cannot be dispensed.", nameof(inventoryItemId));

        if (unitsPerPackage <= 0)
            throw new ArgumentException("Units per package must be greater than zero.", nameof(unitsPerPackage));

        if (packageUnitOfMeasureId is not null && packageUnitOfMeasureId == dispensingUnitOfMeasureId && unitsPerPackage != 1)
            throw new ArgumentException("When the package and dispensing units are the same, units per package must be 1.", nameof(unitsPerPackage));

        // An administration unit without its factor (or the other way round) is half a conversion:
        // a dose could be named but never computed, so the pair is required together (spec §5.2).
        if (administrationUnitOfMeasureId is null != administrationUnitsPerDispensingUnit is null)
            throw new ArgumentException("An administration unit and its units-per-dispensing-unit factor are set together.", nameof(administrationUnitOfMeasureId));

        if (administrationUnitsPerDispensingUnit is <= 0)
            throw new ArgumentException("Administration units per dispensing unit must be greater than zero.", nameof(administrationUnitsPerDispensingUnit));

        if (administrationUnitOfMeasureId is not null && administrationUnitOfMeasureId == dispensingUnitOfMeasureId && administrationUnitsPerDispensingUnit != 1)
            throw new ArgumentException("When the administration and dispensing units are the same, the factor must be 1.", nameof(administrationUnitsPerDispensingUnit));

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
        AdministrationUnitOfMeasureId = administrationUnitOfMeasureId;
        AdministrationUnitsPerDispensingUnit = administrationUnitsPerDispensingUnit;
        IsPreferred = isPreferred;
        SubstitutionGroupId = substitutionGroupId;
        MarketAuthorizationNumber = Trimmed(marketAuthorizationNumber);
        MarketAuthorizationExpiry = marketAuthorizationExpiry;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
