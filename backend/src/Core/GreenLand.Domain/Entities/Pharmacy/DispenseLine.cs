using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One product/lot drawn for a dispense (spec §24, §10). Carries the whole traceability chain the
/// spec asks for -- concept, product, Inventory item, lot, expiry and the Inventory transaction id --
/// so a recall can answer "which patients received this batch" from pharmacy data alone (§39).
///
/// A line has no quantity-on-hand of its own: <see cref="InventoryTransactionId"/> is the proof that
/// the stock actually moved, and it is null until Inventory says so.
/// </summary>
public sealed class DispenseLine : AuditableEntity
{
    public Guid DispenseId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    /// <summary>Denormalized from the product so a line resolves its stock item without a second hop.</summary>
    public Guid InventoryItemId { get; private set; }

    /// <summary>Quantity in dispensing units.</summary>
    public decimal Quantity { get; private set; }

    public Guid? StockLotId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    /// <summary>
    /// The Inventory movement that took this quantity off the shelf. Null while the dispense is a
    /// draft or its stock commit failed; a finalized line always has one (spec §8.1, §51).
    /// </summary>
    public Guid? InventoryTransactionId { get; private set; }

    /// <summary>
    /// The idempotency key sent to Inventory. Stable per line, so a retried finalize reconciles to
    /// the movement already posted instead of issuing the stock twice (spec §51, §53.5).
    /// </summary>
    public string StockSourceKey { get; private set; } = null!;

    /// <summary>Set when the pharmacist chose a lot other than the FEFO suggestion (spec §10).</summary>
    public bool IsLotOverride { get; private set; }

    public Guid? LotOverrideReasonItemId { get; private set; }

    private DispenseLine()
    {
    }

    public static DispenseLine Create(
        Guid dispenseId,
        Guid medicationConceptId,
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        Guid? stockLotId = null,
        string? lotNumber = null,
        DateOnly? expiryDate = null,
        bool isLotOverride = false,
        Guid? lotOverrideReasonItemId = null)
    {
        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required.", nameof(dispenseId));

        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A product is required.", nameof(medicationProductId));

        if (inventoryItemId == Guid.Empty)
            throw new ArgumentException("An Inventory item is required.", nameof(inventoryItemId));

        if (quantity <= 0)
            throw new ArgumentException("Quantity must be greater than zero.", nameof(quantity));

        var line = new DispenseLine
        {
            DispenseId = dispenseId,
            MedicationConceptId = medicationConceptId,
            MedicationProductId = medicationProductId,
            InventoryItemId = inventoryItemId,
            Quantity = quantity,
            StockLotId = stockLotId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            IsLotOverride = isLotOverride,
            LotOverrideReasonItemId = lotOverrideReasonItemId,
        };

        // Derived from the line's own id so the key is stable across retries without the caller
        // having to invent and persist one.
        line.StockSourceKey = $"PHARM-DL-{line.Id:N}";

        return line;
    }

    /// <summary>
    /// Copies the lot's number and expiry onto the line after the stock movement, so the traceability
    /// kept here matches the lot Inventory actually drew from rather than what was requested (spec §10).
    /// </summary>
    public void StampLot(string lotNumber, DateOnly? expiryDate)
    {
        if (string.IsNullOrWhiteSpace(lotNumber))
            throw new ArgumentException("A lot number is required.", nameof(lotNumber));

        LotNumber = lotNumber.Trim();
        ExpiryDate = expiryDate;
    }

    /// <summary>Records the Inventory movement that fulfilled this line. Set once and never rewritten.</summary>
    public void AttachInventoryTransaction(Guid inventoryTransactionId)
    {
        if (inventoryTransactionId == Guid.Empty)
            throw new ArgumentException("An Inventory transaction id is required.", nameof(inventoryTransactionId));

        if (InventoryTransactionId is not null && InventoryTransactionId != inventoryTransactionId)
            throw new InvalidOperationException("This dispense line is already reconciled to a different Inventory transaction.");

        InventoryTransactionId = inventoryTransactionId;
    }
}
