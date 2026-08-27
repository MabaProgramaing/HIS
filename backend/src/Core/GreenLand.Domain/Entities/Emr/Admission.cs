using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Inpatient admission (spec §8). Location changes go through Transfer* so every move is
/// preserved as an AdmissionTransfer row — the admission itself only carries the current
/// location and responsible provider.
/// </summary>
public sealed class Admission : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public AdmissionType AdmissionType { get; private set; }

    public AdmissionSource Source { get; private set; }

    public Guid AdmittingProviderId { get; private set; }

    /// <summary>Current clinically responsible provider; starts as the admitting provider and changes via responsibility transfer.</summary>
    public Guid ResponsibleProviderId { get; private set; }

    /// <summary>Coded admitting diagnosis (DiagnosisDefinition, policy §12); <see cref="AdmittingDiagnosisText"/> keeps the text snapshot.</summary>
    public Guid? AdmittingDiagnosisId { get; private set; }

    public string? AdmittingDiagnosisText { get; private set; }

    public Guid WardId { get; private set; }

    public Guid RoomId { get; private set; }

    public Guid BedId { get; private set; }

    public DateTimeOffset AdmittedAt { get; private set; }

    public AdmissionStatus Status { get; private set; }

    public DateTimeOffset? PlannedDischargeAt { get; private set; }

    public DateTimeOffset? DischargedAt { get; private set; }

    public EncounterDispositionType? DischargeDisposition { get; private set; }

    public string? CancellationReason { get; private set; }

    private Admission()
    {
    }

    public static Admission Create(
        Guid patientId,
        AdmissionType admissionType,
        AdmissionSource source,
        Guid admittingProviderId,
        Guid wardId,
        Guid roomId,
        Guid bedId,
        DateTimeOffset admittedAt,
        Guid? encounterId = null,
        Guid? admittingDiagnosisId = null,
        string? admittingDiagnosisText = null,
        DateTimeOffset? plannedDischargeAt = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (admittingProviderId == Guid.Empty)
            throw new ArgumentException("Admitting provider is required.", nameof(admittingProviderId));

        if (wardId == Guid.Empty || roomId == Guid.Empty || bedId == Guid.Empty)
            throw new ArgumentException("Ward, room and bed are required.", nameof(bedId));

        var admission = new Admission
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AdmissionType = admissionType,
            Source = source,
            AdmittingProviderId = admittingProviderId,
            ResponsibleProviderId = admittingProviderId,
            AdmittingDiagnosisId = admittingDiagnosisId,
            AdmittingDiagnosisText = string.IsNullOrWhiteSpace(admittingDiagnosisText) ? null : admittingDiagnosisText.Trim(),
            WardId = wardId,
            RoomId = roomId,
            BedId = bedId,
            AdmittedAt = admittedAt,
            Status = AdmissionStatus.Active,
            PlannedDischargeAt = plannedDischargeAt,
        };

        admission.AddDomainEvent(new PatientAdmittedDomainEvent(admission.Id, admission.PatientId, admission.WardId));

        return admission;
    }

    public void TransferLocation(Guid wardId, Guid roomId, Guid bedId, AdmissionTransferType transferType)
    {
        EnsureActive();

        if (wardId == Guid.Empty || roomId == Guid.Empty || bedId == Guid.Empty)
            throw new ArgumentException("Ward, room and bed are required.", nameof(bedId));

        WardId = wardId;
        RoomId = roomId;
        BedId = bedId;

        AddDomainEvent(new PatientTransferredDomainEvent(Id, PatientId, transferType));
    }

    public void TransferResponsibility(Guid toProviderId)
    {
        EnsureActive();

        if (toProviderId == Guid.Empty)
            throw new ArgumentException("A provider is required.", nameof(toProviderId));

        ResponsibleProviderId = toProviderId;

        AddDomainEvent(new PatientTransferredDomainEvent(Id, PatientId, AdmissionTransferType.ClinicalResponsibility));
    }

    public void PlanDischarge(DateTimeOffset plannedDischargeAt)
    {
        EnsureActive();
        PlannedDischargeAt = plannedDischargeAt;
    }

    public void Discharge(DateTimeOffset dischargedAt, EncounterDispositionType disposition)
    {
        EnsureActive();

        Status = AdmissionStatus.Discharged;
        DischargedAt = dischargedAt;
        DischargeDisposition = disposition;

        AddDomainEvent(new PatientDischargedDomainEvent(Id, PatientId, disposition));
    }

    public void Cancel(string reason)
    {
        EnsureActive();

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.", nameof(reason));

        Status = AdmissionStatus.Cancelled;
        CancellationReason = reason.Trim();
    }

    private void EnsureActive()
    {
        if (Status != AdmissionStatus.Active)
            throw new InvalidOperationException($"An admission in status '{Status}' cannot be changed.");
    }
}
