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

    /// <summary>
    /// The frequency catalogue item the prescriber chose, carried across from the clinical order so
    /// pharmacy can read its dosing semantics instead of re-parsing <see cref="FrequencyDisplay"/>
    /// (HIS-105). Null when the order was written with frequency text and no catalogue item, which
    /// the unmapped-frequency report exists to surface: a per-day dose limit cannot be evaluated for
    /// such an order, and guessing "once daily" would be worse than saying so.
    /// </summary>
    public Guid? FrequencyItemId { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public OrderPriority Priority { get; private set; }

    /// <summary>Set when a pharmacy location takes the order for fulfilment (spec §4 routing).</summary>
    public Guid? PharmacyLocationId { get; private set; }

    public PharmacyOrderStatus Status { get; private set; }

    /// <summary>
    /// Which version of the clinical order this row is. A verification records the version it
    /// reviewed, so an amended order cannot inherit a verification of its earlier text (spec §15,
    /// §53.5). Since HIS-082 each version is its own row: v2 is a new <see cref="PharmacyOrder"/>
    /// carrying <c>OrderVersion = 2</c>, not a rewrite of v1.
    /// </summary>
    public int OrderVersion { get; private set; }

    /// <summary>
    /// The live version of this clinical order (HIS-082). Intake, the queue and every feature that
    /// resolves an order from <see cref="MedicationOrderId"/> look for this one; the earlier rows
    /// stay for history and keep the dispenses that were made against them.
    /// </summary>
    public bool IsCurrentVersion { get; private set; }

    /// <summary>The version this one replaced, or null for the first version (spec §15).</summary>
    public Guid? SupersedesPharmacyOrderId { get; private set; }

    /// <summary>
    /// Why this version exists, or why the order was stopped -- the prescriber's reason as the EMR
    /// recorded it. Null when the EMR gave none; pharmacy never invents one.
    /// </summary>
    public string? AmendmentReason { get; private set; }

    /// <summary>
    /// Where the order stood when a hold arrived, so resuming puts it back rather than to the start
    /// of the pipeline (spec §12 held queue). Null whenever the order is not held.
    /// </summary>
    public PharmacyOrderStatus? StatusBeforeHold { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    /// <summary>
    /// When <see cref="Status"/> last changed (HIS-062). The queue board's stage timer and SLA judgement
    /// run from this, not from <c>UpdatedAt</c>, which a priority re-grade or a routing change also moves.
    /// </summary>
    public DateTimeOffset StatusChangedAt { get; private set; }

    /// <summary>Quantity requested, counted in <see cref="QuantityUnitOfMeasureId"/>.</summary>
    public decimal? RequestedQuantity { get; private set; }

    /// <summary>
    /// The unit <see cref="RequestedQuantity"/> is counted in (spec §5.2; HIS-110).
    ///
    /// <para>
    /// Null means the unit is not recorded, and the readers fall back to the product's default unit
    /// — which is the convention this field exists to end, kept only so that orders written before
    /// HIS-110 still behave exactly as they did. The unmapped-quantity report lists them.
    /// </para>
    ///
    /// <para>
    /// A bare number is only safe while everyone agrees what it counts. "30" against a 10-tablet box
    /// is 30 tablets to a prescriber and 30 boxes to a storeman, and nothing in the row says which.
    /// </para>
    /// </summary>
    public Guid? QuantityUnitOfMeasureId { get; private set; }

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
        string? instructions = null,
        Guid? frequencyItemId = null,
        Guid? quantityUnitOfMeasureId = null)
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
            FrequencyItemId = frequencyItemId,
            StartDate = startDate,
            EndDate = endDate,
            Priority = priority,
            Status = PharmacyOrderStatus.Received,
            OrderVersion = 1,
            IsCurrentVersion = true,
            ReceivedAt = receivedAt,
            StatusChangedAt = receivedAt,
            RequestedQuantity = requestedQuantity,
            QuantityUnitOfMeasureId = quantityUnitOfMeasureId,
            Instructions = Trimmed(instructions),
        };
    }

    /// <summary>
    /// Takes an amendment to the clinical order and returns the <em>next version</em> as its own row,
    /// freezing this one (spec §15: "order modifications create a new version or amendment
    /// relationship; do not silently overwrite"; HIS-082).
    ///
    /// The caller must add the returned order to the <c>PharmacyOrders</c> set. Nothing is copied
    /// forward except the identity of the clinical order and the routing: the new version starts at
    /// <see cref="PharmacyOrderStatus.Received"/> with nothing dispensed, because what was dispensed
    /// was dispensed against the previous text and stays attached to it. That is the difference
    /// between a version and an edit, and it is the reason a pharmacist can still answer "what was
    /// this patient actually given, and under which order" a year later.
    /// </summary>
    public PharmacyOrder Amend(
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
        string? instructions,
        string? amendmentReason = null,
        decimal? requestedQuantity = null,
        Guid? frequencyItemId = null,
        Guid? quantityUnitOfMeasureId = null)
    {
        if (string.IsNullOrWhiteSpace(medicationDisplay))
            throw new ArgumentException("A medication description is required.", nameof(medicationDisplay));

        if (IsClosed)
            throw new InvalidOperationException($"A pharmacy order in status '{Status}' cannot be amended.");

        var next = Create(
            MedicationOrderId,
            PatientId,
            EncounterId,
            medicationDisplay,
            route,
            startDate,
            at,
            medicationConceptId,
            doseDisplay,
            doseValue,
            doseUnitItemId,
            frequencyDisplay,
            endDate,
            priority,
            requestedQuantity ?? RequestedQuantity,
            instructions,
            frequencyItemId,
            // An amendment that does not restate the quantity keeps the unit it was counted in.
            quantityUnitOfMeasureId ?? QuantityUnitOfMeasureId);

        next.OrderVersion = OrderVersion + 1;
        next.SupersedesPharmacyOrderId = Id;
        next.AmendmentReason = Trimmed(amendmentReason);
        next.PharmacyLocationId = PharmacyLocationId;

        // The old version is frozen, not deleted: its dispenses, its verification and its reason for
        // existing all stay readable.
        IsCurrentVersion = false;
        StatusBeforeHold = null;
        SetStatus(PharmacyOrderStatus.Superseded, at);

        return next;
    }

    /// <summary>
    /// The prescriber stopped the order (spec §15). Future dispensing stops; everything already
    /// dispensed stays on this row and on its dispenses. Unlike the behaviour this replaced, a
    /// part-dispensed order is <em>not</em> left in <see cref="PharmacyOrderStatus.PartiallyDispensed"/>,
    /// which would have kept it dispensable.
    /// </summary>
    public void Discontinue(DateTimeOffset at, string? reason = null)
    {
        if (Status is PharmacyOrderStatus.Dispensed or PharmacyOrderStatus.Superseded)
            return;

        AmendmentReason = Trimmed(reason) ?? AmendmentReason;
        StatusBeforeHold = null;
        SetStatus(PharmacyOrderStatus.Discontinued, at);
    }

    /// <summary>
    /// The prescriber put the order on hold (spec §12 held queue). Remembers where it stood so a
    /// resume can put it back; a hold from anywhere in the pipeline is accepted, because the
    /// prescriber's decision does not wait for the order to reach a convenient stage.
    /// </summary>
    public void HoldForPrescriber(DateTimeOffset at)
    {
        if (IsClosed || Status is PharmacyOrderStatus.OnHold or PharmacyOrderStatus.Discontinued)
            return;

        StatusBeforeHold = Status;
        SetStatus(PharmacyOrderStatus.OnHold, at);
    }

    /// <summary>
    /// The hold was lifted (spec §12). The order goes back where it was, not to the start: the
    /// verification it already has is a verification of this same version and still counts.
    /// </summary>
    public void Resume(DateTimeOffset at)
    {
        if (Status is not PharmacyOrderStatus.OnHold)
            return;

        var target = StatusBeforeHold
                     ?? (DispensedQuantity > 0 ? PharmacyOrderStatus.PartiallyDispensed : PharmacyOrderStatus.Received);

        StatusBeforeHold = null;
        SetStatus(target, at);
    }

    /// <summary>Links the pharmacy concept a pharmacist mapped an unresolved order to (spec §15).</summary>
    public void ResolveMedication(Guid medicationConceptId)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication concept is required.", nameof(medicationConceptId));

        MedicationConceptId = medicationConceptId;
    }

    /// <summary>
    /// Sends the order to the pharmacy that will fill it. This is where an order becomes demand a
    /// particular shelf can be short of, so it is also where the stock worklist is told (HIS-111).
    /// </summary>
    public void AssignToLocation(Guid pharmacyLocationId)
    {
        PharmacyLocationId = pharmacyLocationId;

        // Only a live version raises: a superseded one is not demand any more, and re-assigning the
        // same order raises again on purpose -- the evaluator recomputes rather than accumulates, so
        // a second look is free and a missed one is a shortage nobody sees.
        if (IsCurrentVersion && !IsClosed)
            AddDomainEvent(new PharmacyOrderQueuedDomainEvent(Id, MedicationConceptId, pharmacyLocationId));
    }

    /// <summary>
    /// The rule that chose this order's location, and why, in words (spec §4; HIS-091). A pharmacist
    /// asked "why did this go to the main pharmacy" gets a rule name back rather than a shrug, and
    /// somebody changing the rules can see which orders the change would have moved.
    /// </summary>
    public Guid? RoutingRuleId { get; private set; }

    public string? RoutingReason { get; private set; }

    public DateTimeOffset? RoutedAt { get; private set; }

    /// <summary>Routed automatically by the engine; a manual assignment clears the rule and says so.</summary>
    public void RouteToLocation(Guid pharmacyLocationId, Guid? routingRuleId, string reason, DateTimeOffset at)
    {
        PharmacyLocationId = pharmacyLocationId;
        RoutingRuleId = routingRuleId;
        RoutingReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        RoutedAt = at;
    }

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

    /// <summary>
    /// A pharmacy-side hold (a verification that parked the order). Remembers where it stood so
    /// <see cref="Resume"/> puts it back, exactly as a prescriber hold does.
    /// </summary>
    public void MarkOnHold(DateTimeOffset at)
    {
        if (Status is PharmacyOrderStatus.OnHold)
            return;

        var previous = Status;

        TransitionTo(
            PharmacyOrderStatus.OnHold, at, PharmacyOrderStatus.Received, PharmacyOrderStatus.UnderReview,
            PharmacyOrderStatus.WaitingForClarification, PharmacyOrderStatus.ReadyForPreparation);

        StatusBeforeHold = previous;
    }

    /// <summary>
    /// The order was cancelled (spec §15). Future dispensing stops; everything already dispensed
    /// stays on this row and on its dispenses -- <see cref="DispensedQuantity"/> is not rewound, and
    /// the dispense records are untouched. Until HIS-082 a part-dispensed order was left in
    /// <see cref="PharmacyOrderStatus.PartiallyDispensed"/> to preserve that history, which also left
    /// it dispensable; the status now says cancelled and the history lives where it always did.
    /// </summary>
    public void Cancel(DateTimeOffset at)
    {
        if (Status is PharmacyOrderStatus.Dispensed or PharmacyOrderStatus.Superseded)
            return;

        StatusBeforeHold = null;
        SetStatus(PharmacyOrderStatus.Cancelled, at);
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

        // A retrospective correction against a discontinued order (spec §24) records the quantity
        // without reopening it: the order is still discontinued, and the correction is on the record
        // precisely because it happened after the stop (HIS-082).
        if (IsStopped)
            return;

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

        // A reversal against a version that has since been superseded, cancelled or discontinued
        // corrects the quantity and nothing else: reopening a stopped row would resurrect an order
        // nobody may dispense against (HIS-082). A reversal on a *dispensed* order still reopens it
        // -- that order was never stopped, it was merely complete (spec §28).
        if (IsStopped)
            return;

        SetStatus(DispensedQuantity > 0 ? PharmacyOrderStatus.PartiallyDispensed : PharmacyOrderStatus.ReadyForPreparation, at);
    }

    public decimal? RemainingQuantity => RequestedQuantity is { } requested
        ? Math.Max(0, requested - DispensedQuantity)
        : null;

    /// <summary>
    /// The order was stopped or replaced, rather than finished. Nothing reopens it: a correction to
    /// what was dispensed adjusts the quantity and leaves the status where the decision put it.
    /// </summary>
    private bool IsStopped => Status is PharmacyOrderStatus.Cancelled
        or PharmacyOrderStatus.Rejected
        or PharmacyOrderStatus.Discontinued
        or PharmacyOrderStatus.Superseded;

    public bool IsClosed => Status is PharmacyOrderStatus.Dispensed
        or PharmacyOrderStatus.Cancelled
        or PharmacyOrderStatus.Rejected
        or PharmacyOrderStatus.Discontinued
        or PharmacyOrderStatus.Superseded;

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
        {
            StatusChangedAt = at;

            // Leaving a hold by any route -- resumed, picked up for review, cancelled -- drops the
            // remembered stage, so a later hold cannot restore a stale one.
            if (Status is PharmacyOrderStatus.OnHold)
                StatusBeforeHold = null;
        }

        Status = target;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
