using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One fulfilment document: what was handed out, against which order, from which pharmacy (spec §24).
///
/// Finalization is the point where stock actually leaves the shelf, so the state machine is built
/// around the stock call rather than around the user's click: a dispense goes Draft →
/// PendingStockCommit → Finalized, and a failed Inventory call lands in FailedStockCommit instead of
/// being finalized optimistically (spec §51).
/// </summary>
public sealed class Dispense : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid PharmacyOrderId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    public DispenseStatus Status { get; private set; }

    /// <summary>The pharmacist accountable for the dispense (spec §24 final check).</summary>
    public Guid DispensedByUserId { get; private set; }

    /// <summary>
    /// The second pharmacist on an independent double check. Distinct from
    /// <see cref="DispensedByUserId"/> by construction -- a self-check is not a check (spec §21, §47).
    /// </summary>
    public Guid? CheckedByUserId { get; private set; }

    public DateTimeOffset? FinalizedAt { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Set when the Inventory call failed, so the recovery worklist can explain why (spec §51, §52.5).</summary>
    public string? StockCommitError { get; private set; }

    /// <summary>How many times the stock issue was attempted (the finalize plus every retry) -- the record spec §24 wants of each attempt.</summary>
    public int StockIssueAttemptCount { get; private set; }

    public DateTimeOffset? LastStockIssueAttemptAt { get; private set; }

    /// <summary>The dispense this one reverses, for an append-only correction chain (spec §28).</summary>
    public Guid? ReversalOfDispenseId { get; private set; }

    /// <summary>
    /// Set when this dispense went out against a <see cref="PharmacyOrderStatus.Discontinued"/> order
    /// through the retrospective-correction path (spec §24; HIS-082). A coded reason, never free
    /// text: dispensing after a stop is the kind of exception that has to be countable.
    /// </summary>
    public Guid? RetrospectiveCorrectionReasonItemId { get; private set; }

    /// <summary>
    /// Ward hand-off (spec §12). Deliberately just the fact and the receiver -- a courier/logistics
    /// engine is out of scope, but "did it leave the pharmacy, and who took it" is not.
    /// </summary>
    public DateTimeOffset? DeliveredAt { get; private set; }

    public Guid? ReceivedByUserId { get; private set; }

    public string? DeliveryNotes { get; private set; }

    /// <summary>
    /// A correction reversal (HIS-056): the whole dispense taken back as if it had not happened,
    /// with the stock restored and the charge credited. The original row stays; these fields are
    /// the record of who undid it, why, and -- for controlled medication -- who watched.
    /// </summary>
    public DateTimeOffset? ReversedAt { get; private set; }

    public Guid? ReversedByUserId { get; private set; }

    public Guid? ReversalWitnessUserId { get; private set; }

    public string? ReversalReason { get; private set; }

    private readonly List<DispenseLine> _lines = [];

    /// <summary>Read-side navigation; lines are written by the application layer against their own set.</summary>
    public IReadOnlyCollection<DispenseLine> Lines => _lines.AsReadOnly();

    private Dispense()
    {
    }

    public static Dispense Create(
        string number,
        Guid pharmacyOrderId,
        Guid patientId,
        Guid encounterId,
        Guid pharmacyLocationId,
        Guid dispensedByUserId,
        Guid? checkedByUserId = null,
        string? notes = null,
        Guid? reversalOfDispenseId = null,
        Guid? retrospectiveCorrectionReasonItemId = null)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("A dispense number is required.", nameof(number));

        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (pharmacyLocationId == Guid.Empty)
            throw new ArgumentException("A pharmacy location is required.", nameof(pharmacyLocationId));

        if (dispensedByUserId == Guid.Empty)
            throw new ArgumentException("A dispensing pharmacist is required.", nameof(dispensedByUserId));

        if (checkedByUserId == dispensedByUserId)
            throw new ArgumentException("An independent check must be performed by a second pharmacist.", nameof(checkedByUserId));

        return new Dispense
        {
            Number = number.Trim(),
            PharmacyOrderId = pharmacyOrderId,
            PatientId = patientId,
            EncounterId = encounterId,
            PharmacyLocationId = pharmacyLocationId,
            DispensedByUserId = dispensedByUserId,
            CheckedByUserId = checkedByUserId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            ReversalOfDispenseId = reversalOfDispenseId,
            RetrospectiveCorrectionReasonItemId = retrospectiveCorrectionReasonItemId,
            Status = DispenseStatus.Draft,
        };
    }

    /// <summary>Marks the dispense as awaiting its Inventory movements. Nothing may be added after this point. Each call is one attempt.</summary>
    public void BeginStockCommit(DateTimeOffset? attemptedAt = null)
    {
        TransitionTo(DispenseStatus.PendingStockCommit, DispenseStatus.Draft, DispenseStatus.FailedStockCommit, DispenseStatus.StockIssuePending);
        StockIssueAttemptCount++;
        LastStockIssueAttemptAt = attemptedAt ?? LastStockIssueAttemptAt;
    }

    /// <summary>
    /// Inventory refused at least one line (spec §24; HIS-075): the dispense stays on record, not
    /// final, with the refusal, until a retry issues the rest. Lines that already issued keep their
    /// transactions -- the ledger does not un-move stock because a later line was short.
    /// </summary>
    public void MarkStockIssuePending(string error)
    {
        if (Status is not DispenseStatus.PendingStockCommit)
            throw new InvalidOperationException($"A dispense in status '{Status}' cannot be left pending a stock issue.");

        Status = DispenseStatus.StockIssuePending;
        StockCommitError = string.IsNullOrWhiteSpace(error) ? "Stock issue refused." : error.Trim();
    }

    public bool IsStockIssuePending => Status is DispenseStatus.StockIssuePending;

    /// <summary>
    /// Completes the dispense once every line carries an Inventory transaction id.
    /// <paramref name="isComplete"/> is false when the order still has an unfilled remainder.
    /// </summary>
    public void CompleteStockCommit(DateTimeOffset finalizedAt, bool isComplete)
    {
        if (Status is not DispenseStatus.PendingStockCommit)
            throw new InvalidOperationException($"A dispense in status '{Status}' cannot be finalized.");

        Status = isComplete ? DispenseStatus.Finalized : DispenseStatus.PartiallyFinalized;
        FinalizedAt = finalizedAt;
        StockCommitError = null;

        AddDomainEvent(new DispenseFinalizedDomainEvent(
            Id, Number, PharmacyOrderId, PatientId, EncounterId, PharmacyLocationId, isComplete));
    }

    /// <summary>
    /// Raises the chargeable fact for one line (spec §41). Called by the application layer, which
    /// holds the lines -- the header has no business reaching into them to build a charge.
    /// </summary>
    public void RaiseLineCharged(
        Guid dispenseLineId,
        Guid medicationConceptId,
        string medicationCode,
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        Guid? inventoryTransactionId) =>
        AddDomainEvent(new DispenseLineChargedDomainEvent(
            Id, dispenseLineId, PatientId, EncounterId, medicationConceptId, medicationCode,
            medicationProductId, inventoryItemId, quantity, inventoryTransactionId));

    /// <summary>
    /// Records the ward hand-off. Only a dispense that actually moved stock can be delivered -- a
    /// draft has nothing to hand over (spec §12).
    /// </summary>
    public void MarkDelivered(Guid receivedByUserId, DateTimeOffset deliveredAt, string? notes = null)
    {
        if (!IsFinal)
            throw new InvalidOperationException($"A dispense in status '{Status}' has not been dispensed and cannot be delivered.");

        if (receivedByUserId == Guid.Empty)
            throw new ArgumentException("A receiving user is required.", nameof(receivedByUserId));

        ReceivedByUserId = receivedByUserId;
        DeliveredAt = deliveredAt;
        DeliveryNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        AddDomainEvent(new DispenseDeliveredDomainEvent(Id, Number, PharmacyOrderId, PatientId, receivedByUserId));
    }

    /// <summary>
    /// Records an outpatient hand-over at the counter (spec §13; HIS-084). Distinct from
    /// <see cref="MarkDelivered"/>, which gives a ward's supply to a member of staff: the person who
    /// carries an outpatient prescription out of the building is not a system user, so who they were
    /// and how they were identified live on <c>DispenseHandover</c> and this records only the fact
    /// and the time.
    /// </summary>
    public void MarkHandedOverToPatient(DateTimeOffset at, string? notes = null)
    {
        if (!IsFinal)
            throw new InvalidOperationException($"A dispense in status '{Status}' has not been dispensed and cannot be handed over.");

        DeliveredAt = at;
        DeliveryNotes = string.IsNullOrWhiteSpace(notes) ? DeliveryNotes : notes.Trim();
    }

    /// <summary>
    /// Records that the stock movement did not happen. Deliberately not a cancellation: the dispense
    /// stays visible for recovery rather than disappearing while its stock state is unknown (spec §51).
    /// </summary>
    public void FailStockCommit(string error)
    {
        if (Status is not (DispenseStatus.PendingStockCommit or DispenseStatus.Draft))
            throw new InvalidOperationException($"A dispense in status '{Status}' cannot record a stock failure.");

        Status = DispenseStatus.FailedStockCommit;
        StockCommitError = string.IsNullOrWhiteSpace(error) ? "Stock commit failed." : error.Trim();
    }

    /// <summary>Abandons a dispense that never moved stock.</summary>
    public void Cancel()
    {
        if (Status is not (DispenseStatus.Draft or DispenseStatus.FailedStockCommit or DispenseStatus.StockIssuePending))
            throw new InvalidOperationException($"A dispense in status '{Status}' cannot be cancelled.");

        Status = DispenseStatus.Cancelled;
    }

    /// <summary>
    /// Marks a finalized dispense as reversed as a correction (spec §28, HIS-056). The original is
    /// never deleted or edited -- the paired Inventory reversals and these fields are the record of
    /// what happened. The reason is mandatory because a reversal with no reason is indistinguishable
    /// from a cover-up in the audit trail.
    /// </summary>
    public void MarkReversed(Guid reversedByUserId, string reason, DateTimeOffset reversedAt, Guid? witnessUserId = null)
    {
        if (Status is not (DispenseStatus.Finalized or DispenseStatus.PartiallyFinalized))
            throw new InvalidOperationException($"A dispense in status '{Status}' cannot be reversed.");

        if (reversedByUserId == Guid.Empty)
            throw new ArgumentException("The reversing user is required.", nameof(reversedByUserId));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reversal reason is required.", nameof(reason));

        if (witnessUserId == reversedByUserId)
            throw new ArgumentException("The witness must be a different person from the pharmacist reversing.", nameof(witnessUserId));

        Status = DispenseStatus.Reversed;
        ReversedAt = reversedAt;
        ReversedByUserId = reversedByUserId;
        ReversalWitnessUserId = witnessUserId;
        ReversalReason = reason.Trim();

        AddDomainEvent(new DispenseReversedDomainEvent(
            Id, Number, PharmacyOrderId, PatientId, EncounterId, PharmacyLocationId, reversedByUserId, witnessUserId, ReversalReason));
    }

    /// <summary>
    /// Raises the credit for one reversed line (HIS-056): Billing credits the charge it raised for the
    /// same line id, so the correlation is by identity, not by guessing which invoice line matched.
    /// </summary>
    public void RaiseLineChargeReversed(
        Guid dispenseLineId,
        Guid medicationConceptId,
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        Guid? reversalInventoryTransactionId) =>
        AddDomainEvent(new DispenseLineChargeReversedDomainEvent(
            Id, dispenseLineId, PatientId, EncounterId, medicationConceptId, medicationProductId,
            inventoryItemId, quantity, reversalInventoryTransactionId));

    public bool IsFinal => Status is DispenseStatus.Finalized or DispenseStatus.PartiallyFinalized;

    private void TransitionTo(DispenseStatus target, params DispenseStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
            throw new InvalidOperationException($"Cannot move a dispense from status '{Status}' to '{target}'.");

        Status = target;
    }
}
