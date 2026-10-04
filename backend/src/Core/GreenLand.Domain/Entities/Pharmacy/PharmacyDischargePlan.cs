using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// How far pharmacy has got with a patient's take-home medicines (spec §30; HIS-095).
///
/// This is the status discharge planning reads, so every value has to mean one thing. The dangerous
/// one is the one that is missing from most systems: <see cref="PartiallyReady"/>. A plan where three
/// of four medicines are bagged is not ready, and reporting it as ready is how a patient goes home
/// without an anticoagulant.
/// </summary>
public enum DischargeMedicationStatus
{
    /// <summary>Pharmacy has the plan and has supplied nothing yet.</summary>
    NotStarted = 1,

    /// <summary>Work is under way — something is being prepared, nothing is bagged.</summary>
    InProgress = 2,

    /// <summary>Some medicines are supplied and some are not. Not ready.</summary>
    PartiallyReady = 3,

    /// <summary>Every medicine on the plan is supplied. The only value that means the patient can go.</summary>
    Ready = 4,
}

/// <summary>
/// The take-home supply for one discharge (spec §30; HIS-095).
///
/// One plan per encounter. The lines are what the patient leaves with; the status is computed from
/// them and never set by hand, because a status somebody can type is a status somebody can type
/// wrongly — and "medication ready" is exactly the claim a discharge is held or released on.
/// </summary>
public sealed class PharmacyDischargePlan : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    /// <summary>The discharge summary this was raised from, where it came from one.</summary>
    public Guid? DischargeSummaryId { get; private set; }

    /// <summary>Where the supply is being prepared.</summary>
    public Guid? PharmacyLocationId { get; private set; }

    public DischargeMedicationStatus Status { get; private set; }

    public DateTimeOffset? ReadyAt { get; private set; }

    /// <summary>Set when the last line was supplied, so "how long did pharmacy take" is answerable.</summary>
    public DateTimeOffset StartedAt { get; private set; }

    public string? Notes { get; private set; }

    private readonly List<PharmacyDischargeLine> _lines = [];

    public IReadOnlyCollection<PharmacyDischargeLine> Lines => _lines.AsReadOnly();

    private PharmacyDischargePlan()
    {
    }

    public static PharmacyDischargePlan Open(
        Guid patientId, Guid encounterId, DateTimeOffset startedAt, Guid? dischargeSummaryId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("An encounter is required.", nameof(encounterId));

        return new PharmacyDischargePlan
        {
            PatientId = patientId,
            EncounterId = encounterId,
            DischargeSummaryId = dischargeSummaryId,
            Status = DischargeMedicationStatus.NotStarted,
            StartedAt = startedAt,
        };
    }

    public void AssignToLocation(Guid pharmacyLocationId) => PharmacyLocationId = pharmacyLocationId;

    public PharmacyDischargeLine AddLine(
        string medicationDisplay,
        decimal quantityToSupply,
        int? daysSupply = null,
        Guid? medicationOrderId = null,
        Guid? pharmacyOrderId = null)
    {
        var line = PharmacyDischargeLine.Create(
            Id, medicationDisplay, quantityToSupply, daysSupply, medicationOrderId, pharmacyOrderId);

        _lines.Add(line);
        return line;
    }

    public void RemoveLine(PharmacyDischargeLine line)
    {
        if (line.IsSupplied)
            throw new InvalidOperationException("A medicine already supplied cannot be taken off the plan.");

        _lines.Remove(line);
    }

    /// <summary>
    /// Recomputes the status from the lines and announces it when it moved. Always called after a
    /// line changes: the status is a reading of the lines, never a separate fact.
    /// </summary>
    public bool Recompute(DateTimeOffset now)
    {
        var next = DischargeStatusRules.From(_lines.Count, _lines.Count(l => l.IsSupplied));

        if (next == Status)
            return false;

        Status = next;
        ReadyAt = next is DischargeMedicationStatus.Ready ? now : null;

        AddDomainEvent(new DischargeMedicationStatusChangedDomainEvent(
            Id, PatientId, EncounterId, Status.ToString(), _lines.Count, _lines.Count(l => l.IsSupplied)));

        return true;
    }
}

/// <summary>One take-home medicine (spec §30; HIS-095).</summary>
public sealed class PharmacyDischargeLine : AuditableEntity
{
    public Guid PharmacyDischargePlanId { get; private set; }

    public Guid? MedicationOrderId { get; private set; }

    /// <summary>The take-home pharmacy order this is dispensed against, once there is one.</summary>
    public Guid? PharmacyOrderId { get; private set; }

    public string MedicationDisplay { get; private set; } = null!;

    public decimal QuantityToSupply { get; private set; }

    /// <summary>How long the supply is meant to last (spec §13; HIS-083). Null when the prescriber gave none.</summary>
    public int? DaysSupply { get; private set; }

    public bool IsSupplied { get; private set; }

    public DateTimeOffset? SuppliedAt { get; private set; }

    public Guid? SuppliedByUserId { get; private set; }

    /// <summary>The dispense that supplied it.</summary>
    public Guid? DispenseId { get; private set; }

    /// <summary>The counselling given at hand-over (spec §31; HIS-084).</summary>
    public Guid? CounselingRecordId { get; private set; }

    public DateTimeOffset? LabelPrintedAt { get; private set; }

    public string? Notes { get; private set; }

    private PharmacyDischargeLine()
    {
    }

    internal static PharmacyDischargeLine Create(
        Guid planId,
        string medicationDisplay,
        decimal quantityToSupply,
        int? daysSupply,
        Guid? medicationOrderId,
        Guid? pharmacyOrderId)
    {
        if (string.IsNullOrWhiteSpace(medicationDisplay))
            throw new ArgumentException("A medicine is required.", nameof(medicationDisplay));

        if (quantityToSupply <= 0)
            throw new ArgumentException("A take-home supply of nothing is not a line.", nameof(quantityToSupply));

        if (daysSupply is <= 0)
            throw new ArgumentException("Days supply is a number of days or nothing at all.", nameof(daysSupply));

        return new PharmacyDischargeLine
        {
            PharmacyDischargePlanId = planId,
            MedicationDisplay = medicationDisplay.Trim(),
            QuantityToSupply = quantityToSupply,
            DaysSupply = daysSupply,
            MedicationOrderId = medicationOrderId,
            PharmacyOrderId = pharmacyOrderId,
        };
    }

    public void LinkOrder(Guid pharmacyOrderId) => PharmacyOrderId = pharmacyOrderId;

    public void RecordLabelPrinted(DateTimeOffset at) => LabelPrintedAt = at;

    public void RecordCounseling(Guid counselingRecordId) => CounselingRecordId = counselingRecordId;

    public void MarkSupplied(
        Guid suppliedByUserId, DateTimeOffset suppliedAt, Guid? dispenseId = null, string? notes = null)
    {
        if (suppliedByUserId == Guid.Empty)
            throw new ArgumentException("The pharmacist handing it over is required.", nameof(suppliedByUserId));

        IsSupplied = true;
        SuppliedAt = suppliedAt;
        SuppliedByUserId = suppliedByUserId;
        DispenseId = dispenseId;
        Notes = string.IsNullOrWhiteSpace(notes) ? Notes : notes.Trim();
    }
}

/// <summary>The discharge-readiness rule (spec §30; HIS-095), as a pure function.</summary>
public static class DischargeStatusRules
{
    /// <summary>
    /// What a plan's status is, given how many medicines it has and how many are supplied.
    ///
    /// An empty plan is <see cref="DischargeMedicationStatus.NotStarted"/> and emphatically not
    /// Ready: "no medicines on the plan" means pharmacy has not built it yet, not that the patient
    /// needs nothing. Vacuous readiness is the exact failure mode §30 asks for protection against.
    /// </summary>
    public static DischargeMedicationStatus From(int lineCount, int suppliedCount)
    {
        if (lineCount == 0)
            return DischargeMedicationStatus.NotStarted;

        if (suppliedCount <= 0)
            return DischargeMedicationStatus.InProgress;

        return suppliedCount >= lineCount
            ? DischargeMedicationStatus.Ready
            : DischargeMedicationStatus.PartiallyReady;
    }

    /// <summary>Whether discharge planning may treat the patient as medication-ready.</summary>
    public static bool AllowsDischarge(DischargeMedicationStatus status) =>
        status is DischargeMedicationStatus.Ready;
}
