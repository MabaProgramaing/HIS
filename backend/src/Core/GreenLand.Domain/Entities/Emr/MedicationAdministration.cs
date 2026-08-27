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
