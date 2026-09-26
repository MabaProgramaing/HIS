using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One custody event in the perpetual controlled-drug register (spec §22, §48).
///
/// This is an accountability layer, **not** a second stock ledger. Inventory still owns the physical
/// quantity; every entry that corresponds to a real movement carries that movement's
/// <see cref="InventoryTransactionId"/>, so the register and the ledger reconcile to the same events
/// rather than drifting apart (spec §2, §22).
///
/// Append-only by construction: there is no mutator that changes a posted quantity. A mistake is
/// corrected with a <see cref="ControlledRegisterEntryType.ReversalAdjustment"/> pointing at the
/// entry it reverses.
/// </summary>
public sealed class ControlledDrugRegisterEntry : AuditableEntity
{
    public Guid PharmacyLocationId { get; private set; }

    public Guid MedicationConceptId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    /// <summary>The lot the quantity moved from. The register is kept per lot where lots are tracked (spec §22).</summary>
    public Guid? StockLotId { get; private set; }

    public ControlledRegisterEntryType EntryType { get; private set; }

    /// <summary>Always positive. Direction comes from <see cref="EntryType"/>, so a sign error cannot hide in the data.</summary>
    public decimal Quantity { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public Guid PerformedByUserId { get; private set; }

    /// <summary>Required for waste, destruction and any adjustment (spec §22).</summary>
    public Guid? WitnessUserId { get; private set; }

    /// <summary>
    /// The person on the other side of the custody transfer (HIS-090): the nurse who handed a
    /// quantity back, or who signed for it at the ward door. A chain with one name on each link
    /// records who moved the stock and not who they moved it to or from, which is half a chain.
    /// </summary>
    public Guid? CounterpartyUserId { get; private set; }

    /// <summary>Patient context, where the event was an issue against a patient's order.</summary>
    public Guid? PatientId { get; private set; }

    public Guid? PharmacyOrderId { get; private set; }

    public Guid? DispenseLineId { get; private set; }

    public Guid? PharmacyReturnLineId { get; private set; }

    /// <summary>The Inventory movement this custody event corresponds to, where one exists.</summary>
    public Guid? InventoryTransactionId { get; private set; }

    /// <summary>The entry this one reverses. Set only on a reversal adjustment.</summary>
    public Guid? ReversesEntryId { get; private set; }

    /// <summary>Coded reason, required for waste, destruction and adjustments.</summary>
    public Guid? ReasonItemId { get; private set; }

    public string? Notes { get; private set; }

    private ControlledDrugRegisterEntry()
    {
    }

    public static ControlledDrugRegisterEntry Create(
        Guid pharmacyLocationId,
        Guid medicationConceptId,
        Guid medicationProductId,
        ControlledRegisterEntryType entryType,
        decimal quantity,
        DateTimeOffset occurredAt,
        Guid performedByUserId,
        Guid? stockLotId = null,
        Guid? witnessUserId = null,
        Guid? patientId = null,
        Guid? pharmacyOrderId = null,
        Guid? dispenseLineId = null,
        Guid? pharmacyReturnLineId = null,
        Guid? inventoryTransactionId = null,
        Guid? reversesEntryId = null,
        Guid? reasonItemId = null,
        string? notes = null,
        Guid? counterpartyUserId = null)
    {
        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A pharmacy location is required.", nameof(pharmacyLocationId));

        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication is required.", nameof(medicationConceptId));

        if (quantity <= 0)
            throw new ArgumentException("Quantity must be greater than zero -- direction comes from the entry type.", nameof(quantity));

        if (performedByUserId == Guid.Empty)
            throw new ArgumentException("A performing user is required.", nameof(performedByUserId));

        if (entryType.RequiresWitness())
        {
            if (witnessUserId is null)
                throw new ArgumentException($"A '{entryType}' entry requires a witness.", nameof(witnessUserId));

            if (witnessUserId == performedByUserId)
                throw new ArgumentException("A witness must be someone other than the person performing the event.", nameof(witnessUserId));

            if (reasonItemId is null)
                throw new ArgumentException($"A '{entryType}' entry requires a coded reason.", nameof(reasonItemId));
        }

        if (entryType is ControlledRegisterEntryType.ReversalAdjustment && reversesEntryId is null)
        {
            throw new ArgumentException(
                "A reversal must name the entry it reverses -- that is what makes it a correction rather than a new event.",
                nameof(reversesEntryId));
        }

        return new ControlledDrugRegisterEntry
        {
            PharmacyLocationId = pharmacyLocationId,
            MedicationConceptId = medicationConceptId,
            MedicationProductId = medicationProductId,
            StockLotId = stockLotId,
            CounterpartyUserId = counterpartyUserId,
            EntryType = entryType,
            Quantity = quantity,
            OccurredAt = occurredAt,
            PerformedByUserId = performedByUserId,
            WitnessUserId = witnessUserId,
            PatientId = patientId,
            PharmacyOrderId = pharmacyOrderId,
            DispenseLineId = dispenseLineId,
            PharmacyReturnLineId = pharmacyReturnLineId,
            InventoryTransactionId = inventoryTransactionId,
            ReversesEntryId = reversesEntryId,
            ReasonItemId = reasonItemId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>The quantity's effect on the custody balance: positive for inbound, negative for outbound.</summary>
    public decimal SignedQuantity => EntryType.IsInbound() ? Quantity : -Quantity;
}
