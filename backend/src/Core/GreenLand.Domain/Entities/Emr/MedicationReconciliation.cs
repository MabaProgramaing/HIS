using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Immutable record of a reconciliation decision at a care transition (spec §43) -- create-only, no update method.</summary>
public sealed class MedicationReconciliation : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public Guid MedicationOrderId { get; private set; }

    public MedicationTransitionType TransitionType { get; private set; }

    public MedicationReconciliationClassification Classification { get; private set; }

    public string? Notes { get; private set; }

    public Guid PerformedBy { get; private set; }

    public DateTimeOffset PerformedAt { get; private set; }

    private MedicationReconciliation()
    {
    }

    public static MedicationReconciliation Create(
        Guid patientId,
        Guid encounterId,
        Guid medicationOrderId,
        MedicationTransitionType transitionType,
        MedicationReconciliationClassification classification,
        Guid performedBy,
        DateTimeOffset performedAt,
        string? notes = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (medicationOrderId == Guid.Empty)
            throw new ArgumentException("Medication order is required.", nameof(medicationOrderId));

        if (performedBy == Guid.Empty)
            throw new ArgumentException("Performer is required.", nameof(performedBy));

        var reconciliation = new MedicationReconciliation
        {
            PatientId = patientId,
            EncounterId = encounterId,
            MedicationOrderId = medicationOrderId,
            TransitionType = transitionType,
            Classification = classification,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            PerformedBy = performedBy,
            PerformedAt = performedAt,
        };

        reconciliation.AddDomainEvent(new MedicationReconciliationPerformedDomainEvent(
            reconciliation.Id, reconciliation.PatientId, reconciliation.TransitionType, reconciliation.Classification));

        return reconciliation;
    }
}
