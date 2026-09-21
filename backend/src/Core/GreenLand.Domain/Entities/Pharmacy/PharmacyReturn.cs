using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Medication coming back from a ward or a patient (spec §28). Append-only against the dispense it
/// references: the original dispense is never edited or deleted, because the doses did leave the
/// shelf — the return is the record of what came back.
/// </summary>
public sealed class PharmacyReturn : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid DispenseId { get; private set; }

    public Guid PharmacyOrderId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public Guid PharmacyLocationId { get; private set; }

    public PharmacyReturnStatus Status { get; private set; }

    public Guid ReceivedByUserId { get; private set; }

    /// <summary>
    /// Required when the return involves a controlled medication or any destruction (spec §22, §28).
    /// Enforced by the application layer, which knows the medication's control class.
    /// </summary>
    public Guid? WitnessUserId { get; private set; }

    /// <summary>
    /// The nurse or patient representative who handed the medication back (spec §22; HIS-090).
    /// <see cref="ReceivedByUserId"/> is the pharmacy side of the same handover; a custody record
    /// that names only the receiving pharmacist cannot say where the quantity came from.
    /// </summary>
    public Guid? ReturnedByUserId { get; private set; }

    /// <summary>Coded return reason ("reason-pharmacy-return" catalog, structured-data policy).</summary>
    public Guid? ReasonItemId { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset ReturnedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? StockCommitError { get; private set; }

    private readonly List<PharmacyReturnLine> _lines = [];

    /// <summary>Read-side navigation; lines are written by the application layer against their own set.</summary>
    public IReadOnlyCollection<PharmacyReturnLine> Lines => _lines.AsReadOnly();

    private PharmacyReturn()
    {
    }

    public static PharmacyReturn Create(
        string number,
        Guid dispenseId,
        Guid pharmacyOrderId,
        Guid patientId,
        Guid encounterId,
        Guid pharmacyLocationId,
        Guid receivedByUserId,
        DateTimeOffset returnedAt,
        Guid? witnessUserId = null,
        Guid? reasonItemId = null,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("A return number is required.", nameof(number));

        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required -- a return always references what was given out.", nameof(dispenseId));

        if (receivedByUserId == Guid.Empty)
            throw new ArgumentException("A receiving pharmacist is required.", nameof(receivedByUserId));

        if (witnessUserId == receivedByUserId)
            throw new ArgumentException("A witness must be someone other than the pharmacist receiving the return.", nameof(witnessUserId));

        return new PharmacyReturn
        {
            Number = number.Trim(),
            DispenseId = dispenseId,
            PharmacyOrderId = pharmacyOrderId,
            PatientId = patientId,
            EncounterId = encounterId,
            PharmacyLocationId = pharmacyLocationId,
            ReceivedByUserId = receivedByUserId,
            WitnessUserId = witnessUserId,
            ReasonItemId = reasonItemId,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            ReturnedAt = returnedAt,
            Status = PharmacyReturnStatus.Draft,
        };
    }

    public void BeginStockCommit()
    {
        if (Status is not (PharmacyReturnStatus.Draft or PharmacyReturnStatus.FailedStockCommit))
            throw new InvalidOperationException($"A return in status '{Status}' cannot start a stock commit.");

        Status = PharmacyReturnStatus.PendingStockCommit;
    }

    /// <summary>Names the person who handed the medication back (HIS-090).</summary>
    public void SetReturnedBy(Guid? returnedByUserId) => ReturnedByUserId = returnedByUserId;

    public void CompleteStockCommit(DateTimeOffset completedAt)
    {
        if (Status is not PharmacyReturnStatus.PendingStockCommit)
            throw new InvalidOperationException($"A return in status '{Status}' cannot be completed.");

        Status = PharmacyReturnStatus.Completed;
        CompletedAt = completedAt;
        StockCommitError = null;
    }

    public void FailStockCommit(string error)
    {
        if (Status is not (PharmacyReturnStatus.PendingStockCommit or PharmacyReturnStatus.Draft))
            throw new InvalidOperationException($"A return in status '{Status}' cannot record a stock failure.");

        Status = PharmacyReturnStatus.FailedStockCommit;
        StockCommitError = string.IsNullOrWhiteSpace(error) ? "Stock commit failed." : error.Trim();
    }

    /// <summary>Raised by the application layer once the return has committed, one per line.</summary>
    public void RaiseReturned(
        Guid dispenseLineId, Guid medicationConceptId, decimal quantity, bool restocked) =>
        AddDomainEvent(new MedicationReturnedDomainEvent(
            Id, Number, DispenseId, dispenseLineId, PatientId, EncounterId, medicationConceptId, quantity, restocked));

    public void RaiseWasted(Guid dispenseLineId, Guid medicationConceptId, decimal quantity, bool isControlled) =>
        AddDomainEvent(new MedicationWastedDomainEvent(
            Id, dispenseLineId, medicationConceptId, quantity, isControlled, WitnessUserId));

    /// <summary>
    /// The credit for a returned quantity (spec §28, §41; HIS-093), keyed by the same dispense line
    /// the charge was raised under.
    ///
    /// Raised for every disposition, not only a restock. The patient did not receive the medicine;
    /// whether the pharmacy could put it back on the shelf is the pharmacy's problem, and charging
    /// somebody for a vial that came back because it had been out of the fridge too long would make
    /// the hospital's storage failure into the patient's bill.
    /// </summary>
    public void RaiseLineCredited(
        Guid dispenseLineId,
        Guid medicationConceptId,
        Guid medicationProductId,
        Guid inventoryItemId,
        decimal quantity,
        Guid? inventoryTransactionId) =>
        AddDomainEvent(new DispenseLineChargeReversedDomainEvent(
            DispenseId, dispenseLineId, PatientId, EncounterId, medicationConceptId, medicationProductId,
            inventoryItemId, quantity, inventoryTransactionId, Id));
}
