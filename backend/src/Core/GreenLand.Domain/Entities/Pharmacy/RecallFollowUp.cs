using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The chase for one item of a recalled lot that has already left the pharmacy (spec §39).
///
/// Inventory owns the recall itself and blocks what is still on the shelf; nothing it can do reaches
/// what was already dispensed. This row is that half: one per dispense line or compounded batch that
/// carried the recalled lot, tracking acknowledgement, patient contact, retrieval and the evidence
/// behind whichever outcome it reached.
///
/// It is keyed by the recall plus the thing it chases, so regenerating the list for a recall never
/// duplicates work already done.
/// </summary>
/// <summary>
/// How the recalled lot left the pharmacy (spec §39; HIS-096). Stored rather than inferred from
/// whichever id is set, because the traceability report is read by people asking "where did it go",
/// and four answers with names beat four nullable columns.
/// </summary>
public enum RecallExposureKind
{
    /// <summary>Dispensed to a patient.</summary>
    Dispense = 1,

    /// <summary>Went into a compounded preparation.</summary>
    Preparation = 2,

    /// <summary>Sitting in a sealed or opened kit on a ward (HIS-079).</summary>
    Kit = 3,

    /// <summary>Sent to a ward as floor stock (HIS-078).</summary>
    FloorStock = 4,
}

public sealed class RecallFollowUp : AuditableEntity
{
    /// <summary>The Inventory recall this belongs to. Pharmacy never creates a second recall record.</summary>
    public Guid ProductRecallId { get; private set; }

    public Guid StockLotId { get; private set; }

    /// <summary>The dispense line that carried the lot, when it left as a dispense.</summary>
    public Guid? DispenseLineId { get; private set; }

    /// <summary>The batch that consumed the lot, when it went into a compounded preparation.</summary>
    public Guid? CompoundedPreparationId { get; private set; }

    /// <summary>The kit holding it on a ward (spec §39; HIS-079).</summary>
    public Guid? MedicationKitId { get; private set; }

    /// <summary>The floor-stock line that sent it to a ward (spec §39; HIS-078).</summary>
    public Guid? FloorStockReplenishmentLineId { get; private set; }

    /// <summary>How it left. See <see cref="RecallExposureKind"/>.</summary>
    public RecallExposureKind ExposureKind { get; private set; }

    /// <summary>
    /// The ward the exposure sits on, where it is on one. A recall is chased ward by ward — the
    /// person who can walk to the cupboard is a charge nurse, not a pharmacist.
    /// </summary>
    public Guid? WardId { get; private set; }

    public Guid? PatientId { get; private set; }

    public decimal Quantity { get; private set; }

    /// <summary>
    /// How much actually came back or was destroyed. Partial is the normal case for floor stock and
    /// kits: a ward returns four of the six it was sent and used the other two, and a recall that can
    /// only record all-or-nothing cannot reconcile that.
    /// </summary>
    public decimal RetrievedQuantity { get; private set; }

    /// <summary>What was neither retrieved nor documented as unretrievable. What blocks closure.</summary>
    public decimal UnaccountedQuantity => IsClosed ? 0m : Math.Max(0m, Quantity - RetrievedQuantity);

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public Guid? AcknowledgedByUserId { get; private set; }

    /// <summary>The document held against this outcome (HIS-092), where one was attached.</summary>
    public Guid? AttachmentId { get; private set; }

    public RecallFollowUpStatus Status { get; private set; }

    /// <summary>How the patient was reached -- a call log id, a letter reference. Not the content of it.</summary>
    public string? PatientContactReference { get; private set; }

    /// <summary>What closes this out: a return document number, a destruction certificate.</summary>
    public string? EvidenceReference { get; private set; }

    public string? Notes { get; private set; }

    public Guid? ResolvedByUserId { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    private RecallFollowUp()
    {
    }

    public static RecallFollowUp ForDispenseLine(
        Guid productRecallId, Guid stockLotId, Guid dispenseLineId, decimal quantity, Guid? patientId, Guid? wardId = null)
    {
        if (dispenseLineId == Guid.Empty)
            throw new ArgumentException("A dispense line is required.", nameof(dispenseLineId));

        var followUp = Create(productRecallId, stockLotId, quantity, patientId);
        followUp.DispenseLineId = dispenseLineId;
        followUp.ExposureKind = RecallExposureKind.Dispense;
        followUp.WardId = wardId;
        followUp.RaiseCreated();

        return followUp;
    }

    /// <summary>A kit on a ward still holding the lot (spec §39; HIS-079).</summary>
    public static RecallFollowUp ForKit(
        Guid productRecallId, Guid stockLotId, Guid medicationKitId, decimal quantity, Guid? wardId, Guid? patientId)
    {
        if (medicationKitId == Guid.Empty)
            throw new ArgumentException("A kit is required.", nameof(medicationKitId));

        var followUp = Create(productRecallId, stockLotId, quantity, patientId);
        followUp.MedicationKitId = medicationKitId;
        followUp.ExposureKind = RecallExposureKind.Kit;
        followUp.WardId = wardId;
        followUp.RaiseCreated();

        return followUp;
    }

    /// <summary>Floor stock sent to a ward (spec §39; HIS-078).</summary>
    public static RecallFollowUp ForFloorStock(
        Guid productRecallId, Guid stockLotId, Guid floorStockReplenishmentLineId, decimal quantity, Guid? wardId)
    {
        if (floorStockReplenishmentLineId == Guid.Empty)
            throw new ArgumentException("A floor-stock line is required.", nameof(floorStockReplenishmentLineId));

        var followUp = Create(productRecallId, stockLotId, quantity, null);
        followUp.FloorStockReplenishmentLineId = floorStockReplenishmentLineId;
        followUp.ExposureKind = RecallExposureKind.FloorStock;
        followUp.WardId = wardId;
        followUp.RaiseCreated();

        return followUp;
    }

    public static RecallFollowUp ForPreparation(
        Guid productRecallId, Guid stockLotId, Guid compoundedPreparationId, decimal quantity, Guid? patientId)
    {
        if (compoundedPreparationId == Guid.Empty)
            throw new ArgumentException("A preparation is required.", nameof(compoundedPreparationId));

        var followUp = Create(productRecallId, stockLotId, quantity, patientId);
        followUp.CompoundedPreparationId = compoundedPreparationId;
        followUp.ExposureKind = RecallExposureKind.Preparation;
        followUp.RaiseCreated();

        return followUp;
    }

    // Raised once the row knows what it traces (line or preparation), so the alert can deep-link
    // to the recall and name the patient (HIS-057).
    private void RaiseCreated() => AddDomainEvent(new RecallFollowUpCreatedDomainEvent(
        Id, ProductRecallId, StockLotId, PatientId, DispenseLineId, CompoundedPreparationId, Quantity));

    private static RecallFollowUp Create(Guid productRecallId, Guid stockLotId, decimal quantity, Guid? patientId)
    {
        if (productRecallId == Guid.Empty)
            throw new ArgumentException("A recall is required.", nameof(productRecallId));

        if (stockLotId == Guid.Empty)
            throw new ArgumentException("A stock lot is required.", nameof(stockLotId));

        if (quantity <= 0)
            throw new ArgumentException("Quantity must be greater than zero.", nameof(quantity));

        return new RecallFollowUp
        {
            ProductRecallId = productRecallId,
            StockLotId = stockLotId,
            Quantity = quantity,
            PatientId = patientId,
            Status = RecallFollowUpStatus.Pending,
        };
    }

    /// <summary>
    /// Advances the chase. A terminal outcome needs evidence behind it: "destroyed" with nothing to
    /// point at is the claim a recall reconciliation exists to test.
    /// </summary>
    /// <summary>
    /// The ward has seen it. Progress, not closure — a recall whose follow-ups are merely
    /// acknowledged has not been reconciled, and the balance says so.
    /// </summary>
    public void Acknowledge(Guid byUserId, DateTimeOffset at)
    {
        if (byUserId == Guid.Empty)
            throw new ArgumentException("The person acknowledging is required.", nameof(byUserId));

        if (Status.IsTerminal())
            throw new InvalidOperationException($"This follow-up is already closed as '{Status}'.");

        AcknowledgedAt ??= at;
        AcknowledgedByUserId ??= byUserId;

        if (Status is RecallFollowUpStatus.Pending)
            Status = RecallFollowUpStatus.Acknowledged;
    }

    /// <summary>Links the document held against the outcome (HIS-092).</summary>
    public void AttachEvidence(Guid attachmentId) => AttachmentId = attachmentId;

    public void Record(
        RecallFollowUpStatus status,
        Guid resolvedByUserId,
        DateTimeOffset resolvedAt,
        string? patientContactReference,
        string? evidenceReference,
        string? notes,
        decimal? retrievedQuantity = null)
    {
        if (status is RecallFollowUpStatus.Pending)
            throw new ArgumentException("Recording an outcome cannot leave the follow-up pending.", nameof(status));

        if (resolvedByUserId == Guid.Empty)
            throw new ArgumentException("The person recording the outcome is required.", nameof(resolvedByUserId));

        if (Status.IsTerminal())
            throw new InvalidOperationException($"This follow-up is already closed as '{Status}'.");

        if (status is RecallFollowUpStatus.Returned or RecallFollowUpStatus.Destroyed
            && string.IsNullOrWhiteSpace(evidenceReference))
        {
            throw new ArgumentException(
                "A returned or destroyed item must reference the document that proves it.", nameof(evidenceReference));
        }

        // "Cannot be retrieved" is an acceptable ending, but only a documented one -- otherwise it is
        // the drawer everything unresolved gets swept into.
        if (status is RecallFollowUpStatus.NotRetrievable && string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("Recording an item as not retrievable requires an explanation.", nameof(notes));

        if (status is RecallFollowUpStatus.PatientContacted && string.IsNullOrWhiteSpace(patientContactReference))
            throw new ArgumentException("Contacting a patient requires the reference of that contact.", nameof(patientContactReference));

        if (retrievedQuantity is { } retrieved)
        {
            if (retrieved < 0 || retrieved > Quantity)
            {
                throw new ArgumentException(
                    "Retrieved quantity has to be between nothing and what went out.", nameof(retrievedQuantity));
            }

            RetrievedQuantity = retrieved;
        }
        else if (status is RecallFollowUpStatus.Returned or RecallFollowUpStatus.Destroyed)
        {
            // Said without a figure, "returned" means all of it. Saying nothing and meaning "some"
            // is how a recall closes with stock still on a ward.
            RetrievedQuantity = Quantity;
        }

        Status = status;
        PatientContactReference = Trimmed(patientContactReference) ?? PatientContactReference;
        EvidenceReference = Trimmed(evidenceReference) ?? EvidenceReference;
        Notes = Trimmed(notes) ?? Notes;
        ResolvedByUserId = resolvedByUserId;
        ResolvedAt = resolvedAt;
    }

    public bool IsClosed => Status.IsTerminal();

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
