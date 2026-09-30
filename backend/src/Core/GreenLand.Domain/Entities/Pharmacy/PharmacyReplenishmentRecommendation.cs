using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What the pharmacy should ask the main store for, for one product at one pharmacy location, on one
/// day (spec §11; HIS-076).
///
/// Pharmacy may compute the demand; Inventory and Procurement own the documents that satisfy it. So
/// this is a recommendation and nothing more: it moves no stock, and it becomes real only when
/// someone turns selected rows into a <see cref="DepartmentRequisition"/>, which this row then points
/// at.
///
/// Recomputed nightly and when a dispense finalizes, keyed on (location, product, date): re-running
/// the calculation the same day updates the row in place rather than stacking a second opinion beside
/// the first. A row already turned into a requisition is left exactly as it was requested -- the
/// record of what was asked for must not drift after the asking.
/// </summary>
public sealed class PharmacyReplenishmentRecommendation : AuditableEntity
{
    public Guid PharmacyLocationId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    /// <summary>The Inventory item the quantities are in, denormalised so the requisition can be built without re-reading the product.</summary>
    public Guid InventoryItemId { get; private set; }

    /// <summary>The day this recommendation speaks for; with the location and product, its identity.</summary>
    public DateOnly RecommendationDate { get; private set; }

    public decimal QuantityOnHand { get; private set; }

    public decimal ReservedQuantity { get; private set; }

    public decimal ReorderPoint { get; private set; }

    public decimal ParQuantity { get; private set; }

    public decimal SafetyStock { get; private set; }

    /// <summary>Mean dispensing units leaving this pharmacy per day over the velocity window.</summary>
    public decimal AverageDailyDispensed { get; private set; }

    /// <summary>Days the available stock lasts at that rate; null when nothing has been dispensed to measure.</summary>
    public decimal? CoverDays { get; private set; }

    public int? LeadTimeDays { get; private set; }

    /// <summary>What it takes to reach par plus lead-time demand, before pack rounding.</summary>
    public decimal RawSuggestedQuantity { get; private set; }

    /// <summary>What to actually ask for: the raw quantity rounded up to whole packs.</summary>
    public decimal SuggestedQuantity { get; private set; }

    public decimal UnitsPerPackage { get; private set; }

    // ---- Constraints carried to the requisition line (spec §11) ---------------------------------

    public Guid? RequiredManufacturerId { get; private set; }

    public Guid? DoseFormItemId { get; private set; }

    public Guid? StorageConditionItemId { get; private set; }

    public bool RequiresColdChain { get; private set; }

    public SubstitutionAcceptability SubstitutionAcceptability { get; private set; }

    public SupplyPriority Priority { get; private set; }

    /// <summary>The live shortage that raised the priority, when one did.</summary>
    public Guid? MedicationShortageId { get; private set; }

    // ---- The requisition this became ------------------------------------------------------------

    public Guid? DepartmentRequisitionId { get; private set; }

    public string? DepartmentRequisitionNumber { get; private set; }

    public DateTimeOffset? RequestedAt { get; private set; }

    public Guid? RequestedByUserId { get; private set; }

    public DateTimeOffset CalculatedAt { get; private set; }

    public bool IsRequested => DepartmentRequisitionId is not null;

    private PharmacyReplenishmentRecommendation()
    {
    }

    public static PharmacyReplenishmentRecommendation Create(
        Guid pharmacyLocationId,
        Guid medicationProductId,
        Guid inventoryItemId,
        DateOnly recommendationDate,
        DateTimeOffset calculatedAt)
    {
        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("Pharmacy location is required.", nameof(pharmacyLocationId));

        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("Medication product is required.", nameof(medicationProductId));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("Inventory item is required.", nameof(inventoryItemId));

        return new PharmacyReplenishmentRecommendation
        {
            PharmacyLocationId = pharmacyLocationId,
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            RecommendationDate = recommendationDate,
            CalculatedAt = calculatedAt,
        };
    }

    /// <summary>
    /// Writes the day's figures. Refused once the row has been requested: the requisition is the
    /// record of what was asked for, and a later recalculation must not rewrite its own justification.
    /// </summary>
    public void SetFigures(
        decimal quantityOnHand,
        decimal reservedQuantity,
        decimal reorderPoint,
        decimal parQuantity,
        decimal safetyStock,
        decimal averageDailyDispensed,
        decimal? coverDays,
        int? leadTimeDays,
        decimal rawSuggestedQuantity,
        decimal suggestedQuantity,
        decimal unitsPerPackage,
        DateTimeOffset calculatedAt)
    {
        if (IsRequested)
            throw new InvalidOperationException("A recommendation that has been requisitioned cannot be recalculated.");

        QuantityOnHand = quantityOnHand;
        ReservedQuantity = reservedQuantity;
        ReorderPoint = reorderPoint;
        ParQuantity = parQuantity;
        SafetyStock = safetyStock;
        AverageDailyDispensed = averageDailyDispensed;
        CoverDays = coverDays;
        LeadTimeDays = leadTimeDays;
        RawSuggestedQuantity = rawSuggestedQuantity;
        SuggestedQuantity = suggestedQuantity;
        UnitsPerPackage = unitsPerPackage;
        CalculatedAt = calculatedAt;
    }

    /// <summary>The pharmaceutical constraints as the master data reads today; copied onto the requisition line when the row is requested.</summary>
    public void SetConstraints(
        Guid? requiredManufacturerId,
        Guid? doseFormItemId,
        Guid? storageConditionItemId,
        bool requiresColdChain,
        SubstitutionAcceptability substitutionAcceptability,
        SupplyPriority priority,
        Guid? medicationShortageId)
    {
        if (IsRequested)
            throw new InvalidOperationException("A recommendation that has been requisitioned cannot be recalculated.");

        RequiredManufacturerId = requiredManufacturerId;
        DoseFormItemId = doseFormItemId;
        StorageConditionItemId = storageConditionItemId;
        RequiresColdChain = requiresColdChain;
        SubstitutionAcceptability = substitutionAcceptability;
        Priority = priority;
        MedicationShortageId = medicationShortageId;
    }

    /// <summary>Links the row to the requisition it became. Idempotent: linking the same requisition twice is a no-op.</summary>
    public void MarkRequested(Guid requisitionId, string requisitionNumber, Guid? requestedByUserId, DateTimeOffset requestedAt)
    {
        if (DepartmentRequisitionId == requisitionId)
            return;

        if (IsRequested)
        {
            throw new InvalidOperationException(
                $"This recommendation is already on requisition {DepartmentRequisitionNumber}.");
        }

        if (requisitionId == Guid.Empty)
            throw new ArgumentException("Requisition is required.", nameof(requisitionId));

        if (string.IsNullOrWhiteSpace(requisitionNumber))
            throw new ArgumentException("Requisition number is required.", nameof(requisitionNumber));

        DepartmentRequisitionId = requisitionId;
        DepartmentRequisitionNumber = requisitionNumber.Trim();
        RequestedByUserId = requestedByUserId;
        RequestedAt = requestedAt;
    }
}
