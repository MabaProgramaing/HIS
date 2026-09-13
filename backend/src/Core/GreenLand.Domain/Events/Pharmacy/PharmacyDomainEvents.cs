using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Pharmacy;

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
    Guid? reversalInventoryTransactionId) : IDomainEvent
{
    public Guid DispenseId { get; } = dispenseId;

    public Guid DispenseLineId { get; } = dispenseLineId;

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
