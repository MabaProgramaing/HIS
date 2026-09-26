using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One quantity coming back against one dispense line (spec §28). Keeps the same traceability shape
/// as the dispense line it reverses -- the lot it came from and the Inventory movement that put it
/// back or destroyed it -- so returned and wasted quantities reconcile to the ledger, not just to
/// each other.
/// </summary>
public sealed class PharmacyReturnLine : AuditableEntity
{
    public Guid PharmacyReturnId { get; private set; }

    /// <summary>The dispense line this quantity came from. A return never invents its own product.</summary>
    public Guid DispenseLineId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    /// <summary>Quantity in the dispense line's unit (dispensing units).</summary>
    public decimal Quantity { get; private set; }

    /// <summary>The same quantity in the Inventory item's stock-keeping unit -- what a restock puts back (HIS-071).</summary>
    public decimal? StockQuantity { get; private set; }

    public Guid? StockLotId { get; private set; }

    public ReturnDisposition Disposition { get; private set; }

    /// <summary>Coded reason, required for waste ("reason-pharmacy-waste" catalog, spec §7, §28).</summary>
    public Guid? DispositionReasonItemId { get; private set; }

    /// <summary>The Inventory movement that put the quantity back or recorded its destruction.</summary>
    public Guid? InventoryTransactionId { get; private set; }

    /// <summary>Stable idempotency key for that movement, derived from this line's id.</summary>
    public string StockSourceKey { get; private set; } = null!;

    public string? Notes { get; private set; }

    private PharmacyReturnLine()
    {
    }

    public static PharmacyReturnLine Create(
        Guid pharmacyReturnId,
        Guid dispenseLineId,
        Guid medicationConceptId,
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        ReturnDisposition disposition,
        Guid? stockLotId = null,
        Guid? dispositionReasonItemId = null,
        string? notes = null)
    {
        if (dispenseLineId == Guid.Empty)
            throw new ArgumentException("A dispense line is required.", nameof(dispenseLineId));

        if (quantity <= 0)
            throw new ArgumentException("Quantity must be greater than zero.", nameof(quantity));

        // Destroying or holding medication without a recorded reason leaves a hole in the waste report
        // the spec asks for, and for controlled drugs it leaves a hole in the register (spec §22, §28,
        // §46.4). Restocking needs no reason: the medication simply came back.
        if (disposition is not ReturnDisposition.Restock && dispositionReasonItemId is null)
            throw new ArgumentException($"A '{disposition}' disposition requires a coded reason.", nameof(dispositionReasonItemId));

        var line = new PharmacyReturnLine
        {
            PharmacyReturnId = pharmacyReturnId,
            DispenseLineId = dispenseLineId,
            MedicationConceptId = medicationConceptId,
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            Quantity = quantity,
            Disposition = disposition,
            StockLotId = stockLotId,
            DispositionReasonItemId = dispositionReasonItemId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        line.StockSourceKey = $"PHARM-RL-{line.Id:N}";

        return line;
    }

    public void AttachInventoryTransaction(Guid inventoryTransactionId)
    {
        if (inventoryTransactionId == Guid.Empty)
            throw new ArgumentException("An Inventory transaction id is required.", nameof(inventoryTransactionId));

        if (InventoryTransactionId is not null && InventoryTransactionId != inventoryTransactionId)
            throw new InvalidOperationException("This return line is already reconciled to a different Inventory transaction.");

        InventoryTransactionId = inventoryTransactionId;
    }

    /// <summary>What <see cref="Quantity"/> comes to in stock units; set once, before the movement is posted.</summary>
    public void SetStockQuantity(decimal stockQuantity)
    {
        if (stockQuantity <= 0)
            throw new ArgumentException("Stock quantity must be greater than zero.", nameof(stockQuantity));

        if (InventoryTransactionId is not null)
            throw new InvalidOperationException("The stock quantity of a line cannot change after its stock movement was posted.");

        StockQuantity = stockQuantity;
    }

    /// <summary>Only a restock puts quantity back into available stock; waste and quarantine do not.</summary>
    public bool ReturnsToAvailableStock => Disposition is ReturnDisposition.Restock;
}
