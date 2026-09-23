using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>The three stock worklists the pharmacy works from (spec §9, HIS-072).</summary>
public enum PharmacyStockWorklistKind
{
    /// <summary>Available stock at or below the Inventory reorder point, but not yet out.</summary>
    LowStock = 1,

    /// <summary>An available lot whose expiry falls inside the policy window.</summary>
    NearExpiry = 2,

    /// <summary>Nothing available while orders for the medication are open at the location.</summary>
    StockOut = 3,
}

/// <summary>
/// One line on a pharmacy stock worklist, maintained by the Inventory-event projector rather than
/// read off the ledger on every page load (spec §9 "backed by Inventory events"). A row is opened
/// when its condition is first seen, re-evaluated on every stock event for its item and warehouse,
/// and resolved -- never deleted -- when the condition clears, so the list also says how long a
/// shortage lasted. Quantities are in the Inventory item's stock unit; the pharmacy never edits
/// them here (§9: the UI must not edit on-hand quantities).
/// </summary>
public sealed class PharmacyStockWorklistItem : AuditableEntity
{
    public Guid PharmacyLocationId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public PharmacyStockWorklistKind Kind { get; private set; }

    /// <summary>The lot a near-expiry line is about; <see cref="Guid.Empty"/> on the other two kinds, so the uniqueness index has a value to compare.</summary>
    public Guid StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    /// <summary>Available quantity in stock units when last evaluated (the lot's, for near-expiry).</summary>
    public decimal AvailableQuantity { get; private set; }

    /// <summary>The reorder point the low-stock line was measured against.</summary>
    public decimal? ThresholdQuantity { get; private set; }

    /// <summary>Open pharmacy orders for the medication at the location, for a stock-out line.</summary>
    public int OpenDemandCount { get; private set; }

    public decimal OpenDemandQuantity { get; private set; }

    public DateTimeOffset DetectedAt { get; private set; }

    public DateTimeOffset LastEvaluatedAt { get; private set; }

    /// <summary>Null while the condition holds.</summary>
    public DateTimeOffset? ResolvedAt { get; private set; }

    public bool IsOpen => ResolvedAt is null;

    private PharmacyStockWorklistItem()
    {
    }

    public static PharmacyStockWorklistItem Open(
        Guid pharmacyLocationId,
        Guid warehouseId,
        Guid inventoryItemId,
        Guid medicationProductId,
        Guid medicationConceptId,
        PharmacyStockWorklistKind kind,
        DateTimeOffset now,
        Guid? stockLotId = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null)
    {
        if (pharmacyLocationId == Guid.Empty || warehouseId == Guid.Empty || inventoryItemId == Guid.Empty
            || medicationProductId == Guid.Empty || medicationConceptId == Guid.Empty)
        {
            throw new ArgumentException("A worklist line needs its location, warehouse, item, product and concept.");
        }

        if (kind == PharmacyStockWorklistKind.NearExpiry && (stockLotId is null || stockLotId == Guid.Empty))
            throw new ArgumentException("A near-expiry line is about one lot.", nameof(stockLotId));

        return new PharmacyStockWorklistItem
        {
            PharmacyLocationId = pharmacyLocationId,
            WarehouseId = warehouseId,
            InventoryItemId = inventoryItemId,
            MedicationProductId = medicationProductId,
            MedicationConceptId = medicationConceptId,
            Kind = kind,
            StockLotId = stockLotId ?? Guid.Empty,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            DetectedAt = now,
            LastEvaluatedAt = now,
        };
    }

    /// <summary>Records the latest measurement; a resolved line that qualifies again reopens with a fresh detection time.</summary>
    public void Evaluate(
        decimal availableQuantity, decimal? thresholdQuantity, int openDemandCount, decimal openDemandQuantity,
        DateTimeOffset now, string? lotNumber = null, DateOnly? expiryDate = null)
    {
        if (ResolvedAt is not null)
        {
            ResolvedAt = null;
            DetectedAt = now;
        }

        AvailableQuantity = availableQuantity;
        ThresholdQuantity = thresholdQuantity;
        OpenDemandCount = openDemandCount;
        OpenDemandQuantity = openDemandQuantity;
        LastEvaluatedAt = now;

        if (lotNumber is not null)
            LotNumber = lotNumber;

        if (expiryDate is not null)
            ExpiryDate = expiryDate;
    }

    public void Resolve(DateTimeOffset now)
    {
        if (ResolvedAt is not null)
            return;

        ResolvedAt = now;
        LastEvaluatedAt = now;
    }
}
