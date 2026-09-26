using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// eMAR row (spec §32): one scheduled administration of a medication order. Scheduled first,
/// then a single outcome is recorded (Given or a coded not-given status + reason); a recorded
/// outcome is never rewritten — a correction is a new row.
/// </summary>
public sealed class MedicationAdministration : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid MedicationOrderId { get; private set; }

    public string MedicationName { get; private set; } = null!;

    public string? Dose { get; private set; }

    public string? Route { get; private set; }

    public DateTimeOffset ScheduledAt { get; private set; }

    public DateTimeOffset? AdministeredAt { get; private set; }

    public Guid? AdministeredBy { get; private set; }

    public MedicationAdministrationStatus Status { get; private set; }

    /// <summary>Coded not-given reason ("reason-not-administered" catalog, policy §16); <see cref="NotGivenReason"/> keeps the text snapshot.</summary>
    public Guid? NotGivenReasonItemId { get; private set; }

    public string? NotGivenReason { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>
    /// The administration row this one corrects (HIS-160), mirroring
    /// <see cref="LaboratoryResult.CorrectsResultId"/>.
    ///
    /// <para>
    /// <b>Why this had to exist.</b> A recorded outcome is never rewritten — <c>EnsurePending</c> throws
    /// once a row has one — so a correction is a <b>new row</b>, and until this column existed the eMAR
    /// had <b>no linkage of any kind</b>. A correction could only be <em>inferred</em>, from the pair
    /// <c>(MedicationOrderId, ScheduledAt)</c>, which nothing enforces as unique. The lab result carried
    /// its link all along; the eMAR guessed.
    /// </para>
    ///
    /// <para>
    /// Null for every row written before HIS-160 and for an original administration, which corrects
    /// nothing. <c>AdministrationCorrections</c> prefers the link where it is present and falls back to
    /// the slot inference where it is not, so historical charts read exactly as they did.
    /// </para>
    /// </summary>
    public Guid? CorrectsAdministrationId { get; private set; }

    private MedicationAdministration()
    {
    }

    public static MedicationAdministration Create(
        Guid patientId, Guid medicationOrderId, string medicationName, DateTimeOffset scheduledAt,
        string? dose = null, string? route = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (medicationOrderId == Guid.Empty)
            throw new ArgumentException("Medication order is required.", nameof(medicationOrderId));

        if (string.IsNullOrWhiteSpace(medicationName))
            throw new ArgumentException("Medication name is required.", nameof(medicationName));

        return new MedicationAdministration
        {
            PatientId = patientId,
            MedicationOrderId = medicationOrderId,
            MedicationName = medicationName.Trim(),
            Dose = string.IsNullOrWhiteSpace(dose) ? null : dose.Trim(),
            Route = string.IsNullOrWhiteSpace(route) ? null : route.Trim(),
            ScheduledAt = scheduledAt,
            Status = MedicationAdministrationStatus.Scheduled,
        };
    }

    /// <summary>
    /// A correction of this administration: a new row that says so, rather than a second row in the same
    /// slot that has to be recognised by coincidence (HIS-160). Mirrors
    /// <c>LaboratoryResult.CreateCorrection</c>.
    ///
    /// <para>
    /// The new row starts <c>Scheduled</c> and carries the same order, medication and slot, so the caller
    /// records its outcome through the ordinary <see cref="RecordGiven"/> / <see cref="RecordNotGiven"/>
    /// path. That keeps one way of recording an outcome rather than a second, weaker one — and it is why
    /// this factory does not take an outcome.
    /// </para>
    ///
    /// <para>
    /// The chain is followed transitively: a correction of a correction points at the row it directly
    /// supersedes, and <c>AdministrationCorrections</c> walks to the root.
    /// </para>
    /// </summary>
    public MedicationAdministration CreateCorrection()
    {
        if (Status is MedicationAdministrationStatus.Scheduled)
        {
            throw new InvalidOperationException(
                "A scheduled administration has no recorded outcome to correct; record it instead.");
        }

        return new MedicationAdministration
        {
            PatientId = PatientId,
            MedicationOrderId = MedicationOrderId,
            MedicationName = MedicationName,
            Dose = Dose,
            Route = Route,
            ScheduledAt = ScheduledAt,
            Status = MedicationAdministrationStatus.Scheduled,
            CorrectsAdministrationId = Id,
        };
    }

    public void RecordGiven(Guid administeredBy, DateTimeOffset administeredAt, string? notes = null)
    {
        EnsurePending();

        if (administeredBy == Guid.Empty)
            throw new ArgumentException("The administering nurse is required.", nameof(administeredBy));

        Status = MedicationAdministrationStatus.Given;
        AdministeredBy = administeredBy;
        AdministeredAt = administeredAt;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        AddDomainEvent(new MedicationAdministrationRecordedDomainEvent(Id, PatientId, MedicationName, Status));
    }

    public void RecordNotGiven(
        MedicationAdministrationStatus status, Guid recordedBy, DateTimeOffset recordedAt, string reason,
        Guid? reasonItemId = null, string? notes = null)
    {
        EnsurePending();

        if (status is MedicationAdministrationStatus.Scheduled or MedicationAdministrationStatus.Given)
            throw new ArgumentException("A not-given outcome requires a not-given status.", nameof(status));

        if (recordedBy == Guid.Empty)
            throw new ArgumentException("The recording nurse is required.", nameof(recordedBy));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required when medication is not given.", nameof(reason));

        Status = status;
        AdministeredBy = recordedBy;
        AdministeredAt = recordedAt;
        NotGivenReasonItemId = reasonItemId;
        NotGivenReason = reason.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        AddDomainEvent(new MedicationAdministrationRecordedDomainEvent(Id, PatientId, MedicationName, Status));
    }

    private void EnsurePending()
    {
        if (Status != MedicationAdministrationStatus.Scheduled)
            throw new InvalidOperationException($"An administration in status '{Status}' already has its outcome recorded.");
    }
}
