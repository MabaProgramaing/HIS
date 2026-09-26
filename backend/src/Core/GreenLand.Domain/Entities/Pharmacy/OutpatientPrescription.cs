using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Where a prescription sits over its life (spec §13).</summary>
public enum OutpatientPrescriptionStatus
{
    /// <summary>Filled at least once, or not yet, but there is supply left to collect.</summary>
    Active = 1,

    /// <summary>Every fill it allowed has been collected.</summary>
    Completed = 2,

    /// <summary>Its validity window closed with fills left on it.</summary>
    Expired = 3,

    /// <summary>Stopped before it ran out -- the clinical order was discontinued, or a pharmacist voided it.</summary>
    Cancelled = 4,
}

/// <summary>
/// The outpatient view of a pharmacy order (spec §13; HIS-083): how much is supplied at a time, how
/// many times it may be collected, between which dates, and how many days each fill is meant to
/// last. The pharmacy order stays the working record -- verification, dispensing and the queue are
/// all its -- and this carries only what a prescription has and an inpatient order does not.
///
/// Days supply is the load-bearing number. It is what makes "too soon" answerable: a 30-day supply
/// collected on the 3rd should not be collected again on the 10th, and the only way to know that is
/// to have written down that it was thirty days.
/// </summary>
public sealed class OutpatientPrescription : AuditableEntity
{
    /// <summary>The pharmacy order this prescribes. One prescription per order.</summary>
    public Guid PharmacyOrderId { get; private set; }

    public Guid PatientId { get; private set; }

    /// <summary>Denormalised from the order so the refill rules can ask "the same medicine, anywhere" cheaply.</summary>
    public Guid? MedicationConceptId { get; private set; }

    public DateOnly ValidFrom { get; private set; }

    /// <summary>The last day it may be filled. A prescription with no end is a standing order, not a prescription.</summary>
    public DateOnly ValidUntil { get; private set; }

    /// <summary>What one fill supplies, in dispensing units.</summary>
    public decimal QuantityPerFill { get; private set; }

    /// <summary>How long one fill is meant to last. Null when the prescriber gave none -- then "too soon" cannot be judged and is not.</summary>
    public int? DaysSupply { get; private set; }

    /// <summary>Repeats after the first fill. 0 = one supply and no more.</summary>
    public int RefillsAllowed { get; private set; }

    /// <summary>Fills taken so far, the first one included.</summary>
    public int FillsUsed { get; private set; }

    public DateTimeOffset? LastFilledAt { get; private set; }

    public OutpatientPrescriptionStatus Status { get; private set; }

    /// <summary>
    /// Written outside this hospital and entered here from paper (spec §13). Only where the policy
    /// allows it, and always with the prescriber it names: an external prescription with no
    /// attributable prescriber is a dispensing record with nobody responsible for the decision.
    /// </summary>
    public bool IsExternal { get; private set; }

    public string? ExternalPrescriberName { get; private set; }

    public string? ExternalPrescriberLicence { get; private set; }

    /// <summary>What was seen: the paper's own number, or the reference of the scan held against it.</summary>
    public string? ExternalDocumentReference { get; private set; }

    private OutpatientPrescription()
    {
    }

    public static OutpatientPrescription Create(
        Guid pharmacyOrderId,
        Guid patientId,
        Guid? medicationConceptId,
        DateOnly validFrom,
        DateOnly validUntil,
        decimal quantityPerFill,
        int refillsAllowed,
        int? daysSupply = null)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (quantityPerFill <= 0)
            throw new ArgumentException("The quantity per fill must be greater than zero.", nameof(quantityPerFill));

        if (refillsAllowed < 0)
            throw new ArgumentException("Refills cannot be negative.", nameof(refillsAllowed));

        if (daysSupply is <= 0)
            throw new ArgumentException("Days supply must be greater than zero.", nameof(daysSupply));

        if (validUntil < validFrom)
            throw new ArgumentException("A prescription cannot expire before it starts.", nameof(validUntil));

        return new OutpatientPrescription
        {
            PharmacyOrderId = pharmacyOrderId,
            PatientId = patientId,
            MedicationConceptId = medicationConceptId,
            ValidFrom = validFrom,
            ValidUntil = validUntil,
            QuantityPerFill = quantityPerFill,
            DaysSupply = daysSupply,
            RefillsAllowed = refillsAllowed,
            FillsUsed = 0,
            Status = OutpatientPrescriptionStatus.Active,
        };
    }

    /// <summary>Records who wrote a prescription this pharmacy did not (spec §13).</summary>
    public void MarkExternal(string prescriberName, string? prescriberLicence, string? documentReference)
    {
        if (string.IsNullOrWhiteSpace(prescriberName))
            throw new ArgumentException("An external prescription names its prescriber.", nameof(prescriberName));

        IsExternal = true;
        ExternalPrescriberName = prescriberName.Trim();
        ExternalPrescriberLicence = Trimmed(prescriberLicence);
        ExternalDocumentReference = Trimmed(documentReference);
    }

    /// <summary>Total fills the prescription allows: the original supply plus its repeats.</summary>
    public int FillsAllowed => RefillsAllowed + 1;

    public int FillsRemaining => Math.Max(0, FillsAllowed - FillsUsed);

    public bool IsOpen => Status is OutpatientPrescriptionStatus.Active;

    /// <summary>
    /// Counts a fill that has actually been dispensed. The prescription completes itself when the
    /// last one is taken, so nothing has to remember to close it.
    /// </summary>
    public void RecordFill(DateTimeOffset at)
    {
        if (!IsOpen)
            throw new InvalidOperationException($"A prescription in status '{Status}' cannot be filled.");

        if (FillsRemaining == 0)
            throw new InvalidOperationException("This prescription has no fills left.");

        FillsUsed++;
        LastFilledAt = at;

        if (FillsRemaining == 0)
            Status = OutpatientPrescriptionStatus.Completed;
    }

    /// <summary>Gives back a fill when its dispense is reversed (spec §28), so the supply is collectable again.</summary>
    public void ReverseFill(DateTimeOffset? previousFilledAt)
    {
        if (FillsUsed == 0)
            return;

        FillsUsed--;
        LastFilledAt = previousFilledAt;

        if (Status is OutpatientPrescriptionStatus.Completed)
            Status = OutpatientPrescriptionStatus.Active;
    }

    /// <summary>The validity window has closed with fills still on it.</summary>
    public void Expire()
    {
        if (Status is OutpatientPrescriptionStatus.Active)
            Status = OutpatientPrescriptionStatus.Expired;
    }

    /// <summary>The clinical order was stopped, or a pharmacist voided the prescription.</summary>
    public void Cancel()
    {
        if (Status is OutpatientPrescriptionStatus.Active or OutpatientPrescriptionStatus.Expired)
            Status = OutpatientPrescriptionStatus.Cancelled;
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>
/// One collection against a prescription, tied to the dispense that supplied it (spec §13). Kept as
/// its own row rather than counted off the dispenses, because the refill history has to answer
/// "when was fill 3 taken, how much, for how many days, and did somebody override a refusal to give
/// it" -- and an override is exactly the thing a dispense record does not carry.
/// </summary>
public sealed class OutpatientPrescriptionFill : AuditableEntity
{
    public Guid OutpatientPrescriptionId { get; private set; }

    public Guid DispenseId { get; private set; }

    /// <summary>1 for the original supply, 2 for the first refill, and so on.</summary>
    public int FillNumber { get; private set; }

    public decimal Quantity { get; private set; }

    public int? DaysSupply { get; private set; }

    public DateTimeOffset FilledAt { get; private set; }

    public Guid FilledByUserId { get; private set; }

    /// <summary>The rule a pharmacist filled past, when they did. Null on an ordinary fill.</summary>
    public RefillBlockReason? OverriddenBlock { get; private set; }

    public Guid? OverrideReasonItemId { get; private set; }

    private OutpatientPrescriptionFill()
    {
    }

    public static OutpatientPrescriptionFill Create(
        Guid outpatientPrescriptionId,
        Guid dispenseId,
        int fillNumber,
        decimal quantity,
        DateTimeOffset filledAt,
        Guid filledByUserId,
        int? daysSupply = null,
        RefillBlockReason? overriddenBlock = null,
        Guid? overrideReasonItemId = null)
    {
        if (outpatientPrescriptionId == Guid.Empty)
            throw new ArgumentException("A prescription is required.", nameof(outpatientPrescriptionId));

        if (dispenseId == Guid.Empty)
            throw new ArgumentException("A dispense is required.", nameof(dispenseId));

        if (fillNumber < 1)
            throw new ArgumentException("Fills are numbered from one.", nameof(fillNumber));

        if (quantity <= 0)
            throw new ArgumentException("A fill supplies more than nothing.", nameof(quantity));

        if (overriddenBlock is not null && overrideReasonItemId is null)
            throw new ArgumentException("An override is recorded with its reason.", nameof(overrideReasonItemId));

        return new OutpatientPrescriptionFill
        {
            OutpatientPrescriptionId = outpatientPrescriptionId,
            DispenseId = dispenseId,
            FillNumber = fillNumber,
            Quantity = quantity,
            DaysSupply = daysSupply,
            FilledAt = filledAt,
            FilledByUserId = filledByUserId,
            OverriddenBlock = overriddenBlock,
            OverrideReasonItemId = overrideReasonItemId,
        };
    }
}

/// <summary>
/// Why a fill was refused (spec §13). Modelled like <c>LotBlockReason</c>: an enum rather than a
/// message, so the page can say the right thing in either language and a report can count how often
/// each one is overridden -- which is the number that tells a pharmacy whether its tolerance is set
/// somewhere useful.
/// </summary>
public enum RefillBlockReason
{
    None = 0,

    /// <summary>The prescription's first valid day has not arrived.</summary>
    NotYetValid = 1,

    /// <summary>The last valid day has passed.</summary>
    Expired = 2,

    /// <summary>Every fill has been collected, or the prescription was stopped.</summary>
    NoFillsRemaining = 3,

    /// <summary>Not enough of the previous supply has been used yet, by the policy's tolerance.</summary>
    TooSoon = 4,

    /// <summary>The same medicine went out to this patient recently, on another prescription.</summary>
    DuplicateDispense = 5,
}

/// <summary>
/// The refill rules themselves (spec §13), as pure functions of numbers and dates. Kept out of the
/// handler so every branch can be read in a test without a database, and so the page and the server
/// cannot come to different conclusions about the same prescription.
/// </summary>
public static class OutpatientRefillRules
{
    /// <summary>
    /// The earliest a fill is reasonable: the last fill plus the policy's share of its days supply.
    /// Null when there is nothing to go on -- no previous fill, or no days supply on the
    /// prescription. A pharmacy that does not record days supply gets no too-soon check, which is
    /// the honest outcome rather than a guessed one.
    /// </summary>
    public static DateTimeOffset? EarliestNextFill(DateTimeOffset? lastFilledAt, int? daysSupply, int tolerancePercent)
    {
        if (lastFilledAt is not { } last || daysSupply is not { } days)
            return null;

        var usableDays = days * Math.Clamp(tolerancePercent, 1, 100) / 100d;

        return last.AddDays(usableDays);
    }

    /// <summary>
    /// What stands in the way of filling this prescription now, or <see cref="RefillBlockReason.None"/>.
    /// Order matters: a prescription that is expired and too soon is expired, because that is the
    /// thing the patient has to take back to the prescriber.
    /// </summary>
    public static RefillBlockReason Evaluate(
        OutpatientPrescriptionStatus status,
        DateOnly validFrom,
        DateOnly validUntil,
        int fillsRemaining,
        DateTimeOffset? lastFilledAt,
        int? daysSupply,
        int tolerancePercent,
        DateTimeOffset now,
        bool hasRecentDuplicateElsewhere)
    {
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        if (today < validFrom)
            return RefillBlockReason.NotYetValid;

        if (today > validUntil)
            return RefillBlockReason.Expired;

        if (status is not OutpatientPrescriptionStatus.Active || fillsRemaining <= 0)
            return RefillBlockReason.NoFillsRemaining;

        if (EarliestNextFill(lastFilledAt, daysSupply, tolerancePercent) is { } earliest && now < earliest)
            return RefillBlockReason.TooSoon;

        if (hasRecentDuplicateElsewhere)
            return RefillBlockReason.DuplicateDispense;

        return RefillBlockReason.None;
    }

    /// <summary>
    /// Whether a pharmacist may fill past a refusal. Validity and exhaustion are not judgement
    /// calls -- a prescription that has run out has run out, and only the prescriber can write
    /// another. Too-soon and duplicate are, because the pharmacist can see the reason the patient is
    /// standing there early: travel, a lost bottle, a dose change.
    /// </summary>
    public static bool IsOverridable(RefillBlockReason reason) =>
        reason is RefillBlockReason.TooSoon or RefillBlockReason.DuplicateDispense;
}
