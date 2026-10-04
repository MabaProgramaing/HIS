using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One ingredient lot that actually went into a preparation (spec §33, §34).
///
/// This is the row that makes a compounded product traceable: it names the product and the lot that
/// were consumed, and the Inventory movement that consumed them. A recall on an ingredient lot
/// reaches the finished preparations through here, and from there to the patients who received them.
/// </summary>
public sealed class CompoundingIngredientUse : AuditableEntity
{
    public Guid CompoundedPreparationId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    /// <summary>The quantity actually used, which may differ from what the recipe called for, counted in <see cref="QuantityUnitOfMeasureId"/>.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>
    /// The unit <see cref="Quantity"/> and <see cref="PlannedQuantity"/> are counted in (spec §33;
    /// HIS-110). Null on rows written before the unit was recorded, which the unmapped-quantity
    /// report lists; every new row takes it from the product's own profile, which always has one.
    /// </summary>
    public Guid? QuantityUnitOfMeasureId { get; private set; }

    /// <summary>What the scaled recipe called for, kept so a deviation is visible rather than lost.</summary>
    public decimal? PlannedQuantity { get; private set; }

    /// <summary>The Inventory movement that consumed this quantity.</summary>
    public Guid? InventoryTransactionId { get; private set; }

    /// <summary>Stable idempotency key for that movement, derived from this row's id.</summary>
    public string StockSourceKey { get; private set; } = null!;

    private CompoundingIngredientUse()
    {
    }

    public static CompoundingIngredientUse Create(
        Guid compoundedPreparationId,
        Guid medicationConceptId,
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        Guid? stockLotId = null,
        decimal? plannedQuantity = null,
        Guid? quantityUnitOfMeasureId = null)
    {
        if (compoundedPreparationId == Guid.Empty)
            throw new ArgumentException("A preparation is required.", nameof(compoundedPreparationId));

        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("An ingredient product is required.", nameof(medicationProductId));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An Inventory item is required.", nameof(inventoryItemId));

        if (quantity <= 0)
            throw new ArgumentException("Quantity must be greater than zero.", nameof(quantity));

        var use = new CompoundingIngredientUse
        {
            CompoundedPreparationId = compoundedPreparationId,
            MedicationConceptId = medicationConceptId,
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            StockLotId = stockLotId,
            Quantity = quantity,
            PlannedQuantity = plannedQuantity,
            QuantityUnitOfMeasureId = quantityUnitOfMeasureId,
        };

        use.StockSourceKey = $"PHARM-CU-{use.Id:N}";

        return use;
    }

    public void StampLot(string lotNumber, DateOnly? expiryDate)
    {
        if (string.IsNullOrWhiteSpace(lotNumber))
            throw new ArgumentException("A lot number is required.", nameof(lotNumber));

        LotNumber = lotNumber.Trim();
        ExpiryDate = expiryDate;
    }

    public void AttachInventoryTransaction(Guid inventoryTransactionId)
    {
        if (inventoryTransactionId == Guid.Empty)
            throw new ArgumentException("An Inventory transaction id is required.", nameof(inventoryTransactionId));

        if (InventoryTransactionId is not null && InventoryTransactionId != inventoryTransactionId)
            throw new InvalidOperationException("This ingredient use is already reconciled to a different Inventory transaction.");

        InventoryTransactionId = inventoryTransactionId;
    }

    /// <summary>Used minus planned. Zero when the recipe was followed exactly.</summary>
    public decimal? QuantityDeviation => PlannedQuantity is { } planned ? Quantity - planned : null;
}
