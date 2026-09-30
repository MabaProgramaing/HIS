using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Pharmacy;

/// <summary>
/// An order has both a medication and a pharmacy to fill it from, which is the moment it becomes
/// demand somebody can be short of (spec §9; HIS-111).
///
/// <para>
/// The stock worklist is the "what is this pharmacy short of" list, and it is driven by Inventory
/// events. That leaves one gap, which the projector's own comment named: a stock-out only becomes a
/// worklist line when an order arrives <em>and</em> stock moves. If the shelf is already empty when
/// the order is written, nothing moves, and the shortage stays invisible until the next unrelated
/// stock event for that item — which could be days.
/// </para>
///
/// <para>
/// Raised on assignment rather than on creation because the worklist is per warehouse, and an order
/// with no location yet has no warehouse to be short in.
/// </para>
/// </summary>
public sealed class PharmacyOrderQueuedDomainEvent(
    Guid pharmacyOrderId,
    Guid? medicationConceptId,
    Guid pharmacyLocationId) : IDomainEvent
{
    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid? MedicationConceptId { get; } = medicationConceptId;

    public Guid PharmacyLocationId { get; } = pharmacyLocationId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised once per finalized dispense (spec §49.2 <c>Pharmacy.Dispense.Finalized</c>). Header-level:
/// the chargeable detail rides on <see cref="DispenseLineChargedDomainEvent"/>, one per line, because
/// Billing dedupes charges by the line that produced them (§41).
/// </summary>
public sealed class DispenseFinalizedDomainEvent(
    Guid dispenseId,
    string number,
    Guid pharmacyOrderId,
    Guid patientId,
    Guid encounterId,
    Guid pharmacyLocationId,
    bool isComplete) : IDomainEvent
{
    public Guid DispenseId { get; } = dispenseId;

    public string Number { get; } = number;

    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public Guid PharmacyLocationId { get; } = pharmacyLocationId;

    /// <summary>False when the order still has an unfilled remainder (spec §24 partial fill).</summary>
    public bool IsComplete { get; } = isComplete;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// The chargeable fact for one dispensed line (spec §41). Carries identifiers and quantity only --
/// Pharmacy never prices anything, and Billing decides whether dispense or administration is the
/// charge trigger.
/// </summary>
public sealed class DispenseLineChargedDomainEvent(
    Guid dispenseId,
    Guid dispenseLineId,
    Guid patientId,
    Guid encounterId,
    Guid medicationConceptId,
    string medicationCode,
    Guid medicationProductId,
    Guid inventoryItemId,
    decimal quantity,
    Guid? inventoryTransactionId) : IDomainEvent
{
    public Guid DispenseId { get; } = dispenseId;

    public Guid DispenseLineId { get; } = dispenseLineId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public Guid MedicationConceptId { get; } = medicationConceptId;

    public string MedicationCode { get; } = medicationCode;

    public Guid MedicationProductId { get; } = medicationProductId;

    public Guid InventoryItemId { get; } = inventoryItemId;

    public decimal Quantity { get; } = quantity;

    public Guid? InventoryTransactionId { get; } = inventoryTransactionId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when medication comes back from the ward or the patient (spec §28, §49.2
/// <c>Pharmacy.Medication.Returned</c>). References the original dispense line so Billing can match a
/// credit to the charge it reverses -- Pharmacy never edits an invoice.
/// </summary>
public sealed class MedicationReturnedDomainEvent(
    Guid pharmacyReturnId,
    string number,
    Guid dispenseId,
    Guid dispenseLineId,
    Guid patientId,
    Guid encounterId,
    Guid medicationConceptId,
    decimal quantity,
    bool restocked) : IDomainEvent
{
    public Guid PharmacyReturnId { get; } = pharmacyReturnId;

    public string Number { get; } = number;

    public Guid DispenseId { get; } = dispenseId;

    public Guid DispenseLineId { get; } = dispenseLineId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public Guid MedicationConceptId { get; } = medicationConceptId;

    public decimal Quantity { get; } = quantity;

    /// <summary>True when the quantity went back into available stock; false when it was wasted or quarantined.</summary>
    public bool Restocked { get; } = restocked;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when returned medication is destroyed rather than restocked (spec §28, §49.2
/// <c>Pharmacy.Medication.Wasted</c>). Controlled-drug waste carries its witness, because that is the
/// part a register has to be able to prove (§22).
/// </summary>
public sealed class MedicationWastedDomainEvent(
    Guid pharmacyReturnId,
    Guid dispenseLineId,
    Guid medicationConceptId,
    decimal quantity,
    bool isControlled,
    Guid? witnessUserId) : IDomainEvent
{
    public Guid PharmacyReturnId { get; } = pharmacyReturnId;

    public Guid DispenseLineId { get; } = dispenseLineId;

    public Guid MedicationConceptId { get; } = medicationConceptId;

    public decimal Quantity { get; } = quantity;

    public bool IsControlled { get; } = isControlled;

    public Guid? WitnessUserId { get; } = witnessUserId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>Raised on a pharmacist decision (spec §49.2 <c>Pharmacy.Medication.Verified</c>).</summary>
public sealed class PharmacyOrderVerifiedDomainEvent(
    Guid pharmacyVerificationId,
    Guid pharmacyOrderId,
    Guid patientId,
    int orderVersion,
    string outcome,
    bool clearsForDispensing) : IDomainEvent
{
    public Guid PharmacyVerificationId { get; } = pharmacyVerificationId;

    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid PatientId { get; } = patientId;

    public int OrderVersion { get; } = orderVersion;

    public string Outcome { get; } = outcome;

    public bool ClearsForDispensing { get; } = clearsForDispensing;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when the pharmacist asks the prescriber something (spec §49.2
/// <c>Pharmacy.Medication.ClarificationRequested</c>). The shared platform turns this into the
/// prescriber's task and notification; pharmacy only states that a question exists.
/// </summary>
public sealed class ClarificationRequestedDomainEvent(
    Guid clarificationId,
    Guid pharmacyOrderId,
    Guid patientId,
    Guid? prescriberUserId,
    string issueType) : IDomainEvent
{
    public Guid ClarificationId { get; } = clarificationId;

    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid PatientId { get; } = patientId;

    public Guid? PrescriberUserId { get; } = prescriberUserId;

    public string IssueType { get; } = issueType;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>Raised when the prescriber answers (spec §49.2 <c>Pharmacy.Medication.ClarificationResolved</c>).</summary>
public sealed class ClarificationResolvedDomainEvent(
    Guid clarificationId, Guid pharmacyOrderId, Guid patientId) : IDomainEvent
{
    public Guid ClarificationId { get; } = clarificationId;

    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid PatientId { get; } = patientId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a dispense is handed over to the ward (spec §12). Not a courier engine -- just the
/// hand-off fact, so the ward can see that the medication left the pharmacy and who took it.
/// </summary>
public sealed class DispenseDeliveredDomainEvent(
    Guid dispenseId, string number, Guid pharmacyOrderId, Guid patientId, Guid receivedByUserId) : IDomainEvent
{
    public Guid DispenseId { get; } = dispenseId;

    public string Number { get; } = number;

    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid PatientId { get; } = patientId;

    public Guid ReceivedByUserId { get; } = receivedByUserId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a finalized dispense is reversed as a correction (spec §28, §49.2
/// <c>Pharmacy.Dispense.Reversed</c>, HIS-056). Header-level; the credit Billing needs rides on
/// <see cref="DispenseLineChargeReversedDomainEvent"/>, one per line, mirroring the charge.
/// </summary>
public sealed class DispenseReversedDomainEvent(
    Guid dispenseId,
    string number,
    Guid pharmacyOrderId,
    Guid patientId,
    Guid encounterId,
    Guid pharmacyLocationId,
    Guid reversedByUserId,
    Guid? witnessUserId,
    string reason) : IDomainEvent
{
    public Guid DispenseId { get; } = dispenseId;

    public string Number { get; } = number;

    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public Guid PharmacyLocationId { get; } = pharmacyLocationId;

    public Guid ReversedByUserId { get; } = reversedByUserId;

    /// <summary>Present when the dispense held controlled medication; the register entry names the same person.</summary>
    public Guid? WitnessUserId { get; } = witnessUserId;

    public string Reason { get; } = reason;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// The credit event Billing consumes (spec §41, HIS-056): one per reversed line, keyed by the same
/// line id the charge carried, so Billing reverses exactly the charge it raised and nothing else.
/// </summary>
public sealed class DispenseLineChargeReversedDomainEvent(
    Guid dispenseId,
    Guid dispenseLineId,
    Guid patientId,
    Guid encounterId,
    Guid medicationConceptId,
    Guid medicationProductId,
    Guid inventoryItemId,
    decimal quantity,
    Guid? reversalInventoryTransactionId,
    Guid? pharmacyReturnId = null) : IDomainEvent
{
    public Guid DispenseId { get; } = dispenseId;

    public Guid DispenseLineId { get; } = dispenseLineId;

    /// <summary>
    /// The charge this credits, named rather than implied (spec §28; HIS-093). It is the dispense
    /// line id, because that is the key the charge was raised under -- saying so on the event means
    /// Billing does not have to know that, and a later change of key is one place to fix.
    /// </summary>
    public Guid OriginalChargeSourceId { get; } = dispenseLineId;

    /// <summary>The return that caused the credit, where one did. Null for a dispense reversal.</summary>
    public Guid? PharmacyReturnId { get; } = pharmacyReturnId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public Guid MedicationConceptId { get; } = medicationConceptId;

    public Guid MedicationProductId { get; } = medicationProductId;

    public Guid InventoryItemId { get; } = inventoryItemId;

    public decimal Quantity { get; } = quantity;

    /// <summary>The Inventory reversal that put the quantity back, paired with the issue it undoes.</summary>
    public Guid? ReversalInventoryTransactionId { get; } = reversalInventoryTransactionId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

// ---- Alertable pharmacy events (spec §23, §39, HIS-057) ------------------------------------------
//
// These four exist so a person can be told, through the shared alert rules, rather than to carry a
// fact to another system. Each is raised by the aggregate at the moment the thing a person must act
// on comes into being.

/// <summary>A recall reached a patient: a follow-up row now waits for retrieval, destruction or contact (spec §39).</summary>
public sealed class RecallFollowUpCreatedDomainEvent(
    Guid recallFollowUpId,
    Guid productRecallId,
    Guid stockLotId,
    Guid? patientId,
    Guid? dispenseLineId,
    Guid? compoundedPreparationId,
    decimal quantity) : IDomainEvent
{
    public Guid RecallFollowUpId { get; } = recallFollowUpId;

    public Guid ProductRecallId { get; } = productRecallId;

    public Guid StockLotId { get; } = stockLotId;

    public Guid? PatientId { get; } = patientId;

    public Guid? DispenseLineId { get; } = dispenseLineId;

    public Guid? CompoundedPreparationId { get; } = compoundedPreparationId;

    public decimal Quantity { get; } = quantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// An order for a restricted or approval-required antimicrobial entered the pharmacy queue
/// (spec §23): stewardship has to authorize it before it is verified.
/// </summary>
public sealed class RestrictedAntimicrobialRequestedDomainEvent(
    Guid pharmacyOrderId,
    Guid patientId,
    Guid encounterId,
    Guid medicationConceptId,
    string restrictionLevel,
    Guid? pharmacyLocationId) : IDomainEvent
{
    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public Guid MedicationConceptId { get; } = medicationConceptId;

    public string RestrictionLevel { get; } = restrictionLevel;

    public Guid? PharmacyLocationId { get; } = pharmacyLocationId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>A medication shortage was declared (spec §33): wards and prescribers need the guidance now.</summary>
public sealed class MedicationShortageDeclaredDomainEvent(
    Guid medicationShortageId,
    Guid medicationConceptId,
    Guid? medicationProductId,
    Guid? pharmacyLocationId,
    string severity,
    DateOnly startDate,
    DateOnly? expectedResolutionDate) : IDomainEvent
{
    public Guid MedicationShortageId { get; } = medicationShortageId;

    public Guid MedicationConceptId { get; } = medicationConceptId;

    public Guid? MedicationProductId { get; } = medicationProductId;

    public Guid? PharmacyLocationId { get; } = pharmacyLocationId;

    public string Severity { get; } = severity;

    public DateOnly StartDate { get; } = startDate;

    public DateOnly? ExpectedResolutionDate { get; } = expectedResolutionDate;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>A controlled-drug count did not balance and a discrepancy is open (spec §22): someone has to own it.</summary>
public sealed class ControlledDrugDiscrepancyOpenedDomainEvent(
    Guid discrepancyId,
    string number,
    Guid controlledDrugReconciliationId,
    Guid pharmacyLocationId,
    Guid medicationConceptId,
    decimal variance,
    Guid raisedByUserId) : IDomainEvent
{
    public Guid DiscrepancyId { get; } = discrepancyId;

    public string Number { get; } = number;

    public Guid ControlledDrugReconciliationId { get; } = controlledDrugReconciliationId;

    public Guid PharmacyLocationId { get; } = pharmacyLocationId;

    public Guid MedicationConceptId { get; } = medicationConceptId;

    public decimal Variance { get; } = variance;

    public Guid RaisedByUserId { get; } = raisedByUserId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a pharmacy authorization request is submitted (spec §3.2, §3.3; HIS-085). The shared
/// workflow platform's start seam listens for this; pharmacy neither knows nor cares whether a
/// definition is published for the kind, which is why the request is submitted either way.
/// </summary>
public sealed class PharmacyAuthorizationRequestedDomainEvent(
    Guid requestId,
    string kind,
    int requestVersion,
    Guid? pharmacyOrderId,
    Guid? medicationConceptId,
    Guid? patientId,
    Guid? pharmacyLocationId) : IDomainEvent
{
    public Guid RequestId { get; } = requestId;

    public string Kind { get; } = kind;

    /// <summary>The version being decided; an outcome for any other version is stale (spec §4.2).</summary>
    public int RequestVersion { get; } = requestVersion;

    public Guid? PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid? MedicationConceptId { get; } = medicationConceptId;

    public Guid? PatientId { get; } = patientId;

    public Guid? PharmacyLocationId { get; } = pharmacyLocationId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a pharmacy authorization request is approved or rejected (spec §6; HIS-085). A
/// formulary change that is approved carries the status it asked for, which is what the formulary
/// projector records.
/// </summary>
public sealed class PharmacyAuthorizationDecidedDomainEvent(
    Guid requestId,
    string kind,
    bool approved,
    Guid? pharmacyOrderId,
    Guid? medicationConceptId,
    string? requestedFormularyStatus) : IDomainEvent
{
    public Guid RequestId { get; } = requestId;

    public string Kind { get; } = kind;

    public bool Approved { get; } = approved;

    public Guid? PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid? MedicationConceptId { get; } = medicationConceptId;

    public string? RequestedFormularyStatus { get; } = requestedFormularyStatus;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when a pharmacy authorization request is withdrawn by the person who raised it (HIS-209).
///
/// <para>
/// Separate from <see cref="PharmacyAuthorizationDecidedDomainEvent"/> on purpose: that one answers
/// <i>"was it approved"</i> and a listener reads <c>Approved</c> to act on the outcome. A withdrawal has
/// no outcome — nobody decided anything — so folding it in as "not approved" would make a request the
/// requester simply took back look like one a reviewer refused.
/// </para>
/// </summary>
public sealed class PharmacyAuthorizationCancelledDomainEvent(
    Guid requestId,
    string kind,
    Guid cancelledByUserId,
    Guid? pharmacyOrderId,
    Guid? medicationConceptId) : IDomainEvent
{
    public Guid RequestId { get; } = requestId;

    public string Kind { get; } = kind;

    /// <summary>Who withdrew it. A cancelled controlled-substance authorization must be attributable.</summary>
    public Guid CancelledByUserId { get; } = cancelledByUserId;

    public Guid? PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid? MedicationConceptId { get; } = medicationConceptId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when the take-home supply for a discharge moves between states (spec §30; HIS-095).
///
/// Discharge planning consumes this rather than asking pharmacy: the claim "medication ready" is
/// pharmacy's to make, and it is made only when every line on the plan is supplied. The counts
/// travel with it so a board can say "3 of 4" instead of only "not ready".
/// </summary>
public sealed class DischargeMedicationStatusChangedDomainEvent(
    Guid dischargePlanId,
    Guid patientId,
    Guid encounterId,
    string status,
    int lineCount,
    int suppliedCount) : IDomainEvent
{
    public Guid DischargePlanId { get; } = dischargePlanId;

    public Guid PatientId { get; } = patientId;

    public Guid EncounterId { get; } = encounterId;

    public string Status { get; } = status;

    public int LineCount { get; } = lineCount;

    public int SuppliedCount { get; } = suppliedCount;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// A new order's first dose passed its SLA without reaching the patient (spec §12; HIS-120).
///
/// <para>
/// Raised once per order, by the sweep rather than by anybody's click, because the case it exists
/// for is the one where nobody clicked anything.
/// </para>
/// </summary>
public sealed class FirstDoseOverdueDomainEvent(
    Guid firstDoseTrackingId,
    Guid pharmacyOrderId,
    Guid patientId,
    Guid? pharmacyLocationId,
    string priority,
    string stage,
    bool isPharmacySide,
    int minutesLate) : IDomainEvent
{
    public Guid FirstDoseTrackingId { get; } = firstDoseTrackingId;

    public Guid PharmacyOrderId { get; } = pharmacyOrderId;

    public Guid PatientId { get; } = patientId;

    public Guid? PharmacyLocationId { get; } = pharmacyLocationId;

    public string Priority { get; } = priority;

    /// <summary>Where it actually stopped. A breach with no stage tells the reader nothing they can act on.</summary>
    public string Stage { get; } = stage;

    /// <summary>Whether the pharmacy is the one holding it up, or the ward. Saying "late" without saying "whose" produces a list both sides assume is the other's.</summary>
    public bool IsPharmacySide { get; } = isPharmacySide;

    public int MinutesLate { get; } = minutesLate;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
