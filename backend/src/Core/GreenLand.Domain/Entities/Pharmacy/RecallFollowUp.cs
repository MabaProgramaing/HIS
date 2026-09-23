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
public sealed class RecallFollowUp : AuditableEntity
{
    /// <summary>The Inventory recall this belongs to. Pharmacy never creates a second recall record.</summary>
    public Guid ProductRecallId { get; private set; }

    public Guid StockLotId { get; private set; }

    /// <summary>The dispense line that carried the lot, when it left as a dispense.</summary>
    public Guid? DispenseLineId { get; private set; }

    /// <summary>The batch that consumed the lot, when it went into a compounded preparation.</summary>
    public Guid? CompoundedPreparationId { get; private set; }

    public Guid? PatientId { get; private set; }

    public decimal Quantity { get; private set; }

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
        Guid productRecallId, Guid stockLotId, Guid dispenseLineId, decimal quantity, Guid? patientId)
    {
        if (dispenseLineId == Guid.Empty)
            throw new ArgumentException("A dispense line is required.", nameof(dispenseLineId));

        var followUp = Create(productRecallId, stockLotId, quantity, patientId);
        followUp.DispenseLineId = dispenseLineId;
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
    public void Record(
        RecallFollowUpStatus status,
        Guid resolvedByUserId,
        DateTimeOffset resolvedAt,
        string? patientContactReference,
        string? evidenceReference,
        string? notes)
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
