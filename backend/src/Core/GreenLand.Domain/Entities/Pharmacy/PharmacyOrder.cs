using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Pharmacy's working record for one clinical medication order (spec §15, §48
/// "MedicationOrderReference"). The EMR order stays the authoritative clinical intent; this holds
/// only what pharmacy needs to queue, verify and fulfil it, plus the pharmacy-owned state.
///
/// <see cref="MedicationOrderId"/> is the idempotency key for intake: a replayed order message
/// updates this row rather than creating a second queue entry (spec §15, §53.5).
/// </summary>
public sealed class PharmacyOrder : AuditableEntity
{
    /// <summary>The authoritative EMR order. Unique -- one queue entry per clinical order.</summary>
    public Guid MedicationOrderId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    /// <summary>
    /// The pharmacy concept the order resolved to, via the EMR catalog entry's link. Null when the
    /// order arrived without a resolvable catalog reference: such an order is queued for a pharmacist
    /// to map rather than name-matched, because a guessed medication is a dispensing error (spec §15).
    /// </summary>
    public Guid? MedicationConceptId { get; private set; }

    /// <summary>Display snapshot of what was ordered, for the queue and for medico-legal fidelity.</summary>
    public string MedicationDisplay { get; private set; } = null!;

    public string? DoseDisplay { get; private set; }

    public decimal? DoseValue { get; private set; }

    public Guid? DoseUnitItemId { get; private set; }

    public MedicationRoute Route { get; private set; }

    public string? FrequencyDisplay { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public OrderPriority Priority { get; private set; }

    /// <summary>Set when a pharmacy location takes the order for fulfilment (spec §4 routing).</summary>
    public Guid? PharmacyLocationId { get; private set; }

    public PharmacyOrderStatus Status { get; private set; }

    /// <summary>
    /// Bumped every time the clinical order changes. A verification records the version it reviewed,
    /// so an amended order cannot inherit a verification of its earlier text (spec §15, §53.5).
    /// </summary>
    public int OrderVersion { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    /// <summary>
    /// When <see cref="Status"/> last changed (HIS-062). The queue board's stage timer and SLA judgement
    /// run from this, not from <c>UpdatedAt</c>, which a priority re-grade or a routing change also moves.
    /// </summary>
    public DateTimeOffset StatusChangedAt { get; private set; }

    /// <summary>Quantity requested in dispensing units, when the order expresses one.</summary>
    public decimal? RequestedQuantity { get; private set; }

    /// <summary>Sum of finalized dispense line quantities; drives the partial-fill remainder (spec §12, §13).</summary>
    public decimal DispensedQuantity { get; private set; }

    public string? Instructions { get; private set; }

    private PharmacyOrder()
    {
    }

    public static PharmacyOrder Create(
        Guid medicationOrderId,
        Guid patientId,
        Guid encounterId,
        string medicationDisplay,
        MedicationRoute route,
        DateOnly startDate,
        DateTimeOffset receivedAt,
        Guid? medicationConceptId = null,
        string? doseDisplay = null,
        decimal? doseValue = null,
        Guid? doseUnitItemId = null,
        string? frequencyDisplay = null,
        DateOnly? endDate = null,
        OrderPriority priority = OrderPriority.Routine,
        decimal? requestedQuantity = null,
        string? instructions = null)
    {
        if (medicationOrderId == Guid.Empty)
            throw new ArgumentException("A clinical medication order is required.", nameof(medicationOrderId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(medicationDisplay))
            throw new ArgumentException("A medication description is required.", nameof(medicationDisplay));

        if (requestedQuantity is <= 0)
            throw new ArgumentException("Requested quantity must be greater than zero.", nameof(requestedQuantity));

        return new PharmacyOrder
        {
            MedicationOrderId = medicationOrderId,
            PatientId = patientId,
            EncounterId = encounterId,
            MedicationConceptId = medicationConceptId,
            MedicationDisplay = medicationDisplay.Trim(),
            DoseDisplay = Trimmed(doseDisplay),
            DoseValue = doseValue,
            DoseUnitItemId = doseUnitItemId,
            Route = route,
            FrequencyDisplay = Trimmed(frequencyDisplay),
            StartDate = startDate,
            EndDate = endDate,
            Priority = priority,
            Status = PharmacyOrderStatus.Received,
            OrderVersion = 1,
            ReceivedAt = receivedAt,
            StatusChangedAt = receivedAt,
            RequestedQuantity = requestedQuantity,
            Instructions = Trimmed(instructions),
        };
    }

    /// <summary>
    /// Applies an amendment to the clinical order. Bumps <see cref="OrderVersion"/> and returns the
    /// queue to <see cref="PharmacyOrderStatus.Received"/> unless the order is already closed, so a
    /// changed order is re-reviewed instead of inheriting the previous verification (spec §15).
    /// </summary>
    public void ApplyAmendment(
        DateTimeOffset at,
        string medicationDisplay,
        MedicationRoute route,
        DateOnly startDate,
        Guid? medicationConceptId,
        string? doseDisplay,
        decimal? doseValue,
        Guid? doseUnitItemId,
        string? frequencyDisplay,
        DateOnly? endDate,
        OrderPriority priority,
        string? instructions)
    {
        if (string.IsNullOrWhiteSpace(medicationDisplay))
            throw new ArgumentException("A medication description is required.", nameof(medicationDisplay));

        if (IsClosed)
            throw new InvalidOperationException($"A pharmacy order in status '{Status}' cannot be amended.");

        MedicationConceptId = medicationConceptId;
        MedicationDisplay = medicationDisplay.Trim();
        DoseDisplay = Trimmed(doseDisplay);
        DoseValue = doseValue;
        DoseUnitItemId = doseUnitItemId;
        Route = route;
        FrequencyDisplay = Trimmed(frequencyDisplay);
        StartDate = startDate;
        EndDate = endDate;
        Priority = priority;
        Instructions = Trimmed(instructions);
        OrderVersion++;

        // Anything already dispensed stays dispensed; the remainder goes back into the queue.
        SetStatus(DispensedQuantity > 0 ? PharmacyOrderStatus.PartiallyDispensed : PharmacyOrderStatus.Received, at);
    }

    /// <summary>Links the pharmacy concept a pharmacist mapped an unresolved order to (spec §15).</summary>
    public void ResolveMedication(Guid medicationConceptId)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication concept is required.", nameof(medicationConceptId));

        MedicationConceptId = medicationConceptId;
    }

    public void AssignToLocation(Guid pharmacyLocationId) => PharmacyLocationId = pharmacyLocationId;

    /// <summary>
    /// The Inventory reservation holding this order's stock between verification and dispense
    /// (spec §8.1; HIS-074). Pharmacy keeps only the business reference; the hold itself is
    /// Inventory's. Null when the policy did not call for one, or once it was consumed or released.
    /// </summary>
    public Guid? StockReservationId { get; private set; }

    /// <summary>What was held, in the Inventory item's stock unit, for the record on the order.</summary>
    public decimal? ReservedStockQuantity { get; private set; }

    public void AttachReservation(Guid stockReservationId, decimal reservedStockQuantity)
    {
        if (stockReservationId == Guid.Empty)
            throw new ArgumentException("A reservation id is required.", nameof(stockReservationId));

        if (reservedStockQuantity <= 0)
            throw new ArgumentException("The reserved quantity must be positive.", nameof(reservedStockQuantity));

        StockReservationId = stockReservationId;
        ReservedStockQuantity = reservedStockQuantity;
    }

    /// <summary>The hold was consumed by a dispense or given back; the order no longer points at it.</summary>
    public void ClearReservation()
    {
        StockReservationId = null;
        ReservedStockQuantity = null;
    }

    /// <summary>
    /// Says that this order needs stewardship authorization (spec §23, HIS-057). Called by the
    /// application layer, which knows the concept's restriction tier; the order holds only the
    /// concept id, and a tier below Restricted raises nothing.
    /// </summary>
    public void RaiseRestrictedAntimicrobialRequested(AntimicrobialRestrictionLevel level)
    {
        if (MedicationConceptId is not { } concept)
            throw new InvalidOperationException("An unresolved order cannot be a restricted antimicrobial.");

        if (level is not (AntimicrobialRestrictionLevel.Restricted or AntimicrobialRestrictionLevel.ApprovalRequired))
            return;

        AddDomainEvent(new RestrictedAntimicrobialRequestedDomainEvent(
            Id, PatientId, EncounterId, concept, level.ToString(), PharmacyLocationId));
    }

    /// <summary>
    /// Re-grades urgency. Needed because the clinical medication order carries no priority of its
    /// own, so an order arrives Routine and the pharmacy escalates it when the ward says STAT
    /// (spec §12 queues, §14 priority routing).
    /// </summary>
    public void SetPriority(OrderPriority priority) => Priority = priority;

    public void MarkUnderReview(DateTimeOffset at) => TransitionTo(
        PharmacyOrderStatus.UnderReview, at,
        PharmacyOrderStatus.Received, PharmacyOrderStatus.WaitingForClarification,
        PharmacyOrderStatus.OnHold, PharmacyOrderStatus.PartiallyDispensed);

    public void MarkAwaitingClarification(DateTimeOffset at) => TransitionTo(
        PharmacyOrderStatus.WaitingForClarification, at,
        PharmacyOrderStatus.Received, PharmacyOrderStatus.UnderReview);

    public void MarkReadyForPreparation(DateTimeOffset at) => TransitionTo(
        PharmacyOrderStatus.ReadyForPreparation, at,
        PharmacyOrderStatus.Received, PharmacyOrderStatus.UnderReview,
        PharmacyOrderStatus.WaitingForClarification, PharmacyOrderStatus.PartiallyDispensed);

    public void MarkPrepared(DateTimeOffset at) => TransitionTo(
        PharmacyOrderStatus.Prepared, at, PharmacyOrderStatus.ReadyForPreparation);

    public void MarkReadyForPickup(DateTimeOffset at) => TransitionTo(
        PharmacyOrderStatus.ReadyForPickup, at, PharmacyOrderStatus.Prepared, PharmacyOrderStatus.ReadyForPreparation);

    public void MarkRejected(DateTimeOffset at) => TransitionTo(
        PharmacyOrderStatus.Rejected, at, PharmacyOrderStatus.Received, PharmacyOrderStatus.UnderReview,
        PharmacyOrderStatus.WaitingForClarification);

    public void MarkOnHold(DateTimeOffset at) => TransitionTo(
        PharmacyOrderStatus.OnHold, at, PharmacyOrderStatus.Received, PharmacyOrderStatus.UnderReview,
        PharmacyOrderStatus.WaitingForClarification, PharmacyOrderStatus.ReadyForPreparation);

    /// <summary>
    /// Stops future dispensing while leaving everything already dispensed intact (spec §15). A
    /// partially dispensed order stays partially dispensed rather than being rewritten to Cancelled,
    /// because the doses that left the shelf still happened.
    /// </summary>
    public void Cancel(DateTimeOffset at)
    {
        if (Status is PharmacyOrderStatus.Dispensed)
            return;

        SetStatus(DispensedQuantity > 0 ? PharmacyOrderStatus.PartiallyDispensed : PharmacyOrderStatus.Cancelled, at);
    }

    /// <summary>
    /// Records finalized quantity and moves the order to fully or partially dispensed. When the order
    /// carries no requested quantity (a continuing inpatient order), any dispense counts as partial:
    /// there is nothing to say the supply is complete.
    /// </summary>
    public void RecordDispensed(decimal quantity, DateTimeOffset at)
    {
        if (quantity <= 0)
            throw new ArgumentException("Dispensed quantity must be greater than zero.", nameof(quantity));

        DispensedQuantity += quantity;

        SetStatus(
            RequestedQuantity is { } requested && DispensedQuantity >= requested
                ? PharmacyOrderStatus.Dispensed
                : PharmacyOrderStatus.PartiallyDispensed,
            at);
    }

    /// <summary>Rolls back a reversed dispense so the remainder is dispensable again (spec §28).</summary>
    public void ReverseDispensed(decimal quantity, DateTimeOffset at)
    {
        if (quantity <= 0)
            throw new ArgumentException("Reversed quantity must be greater than zero.", nameof(quantity));

        if (quantity > DispensedQuantity)
            throw new InvalidOperationException("Cannot reverse more than has been dispensed against this order.");

        DispensedQuantity -= quantity;

        SetStatus(DispensedQuantity > 0 ? PharmacyOrderStatus.PartiallyDispensed : PharmacyOrderStatus.ReadyForPreparation, at);
    }

    public decimal? RemainingQuantity => RequestedQuantity is { } requested
        ? Math.Max(0, requested - DispensedQuantity)
        : null;

    public bool IsClosed => Status is PharmacyOrderStatus.Dispensed or PharmacyOrderStatus.Cancelled or PharmacyOrderStatus.Rejected;

    /// <summary>Whether stock may leave the shelf against this order (spec §24).</summary>
    public bool AllowsDispensing => Status is PharmacyOrderStatus.ReadyForPreparation
        or PharmacyOrderStatus.Prepared
        or PharmacyOrderStatus.ReadyForPickup
        or PharmacyOrderStatus.PartiallyDispensed;

    private void TransitionTo(PharmacyOrderStatus target, DateTimeOffset at, params PharmacyOrderStatus[] allowedFrom)
    {
        if (Status == target)
            return;

        if (!allowedFrom.Contains(Status))
            throw new InvalidOperationException($"Cannot move a pharmacy order from status '{Status}' to '{target}'.");

        SetStatus(target, at);
    }

    /// <summary>The one place a status is written, so the stage clock can never be left behind.</summary>
    private void SetStatus(PharmacyOrderStatus target, DateTimeOffset at)
    {
        if (Status != target)
            StatusChangedAt = at;

        Status = target;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
