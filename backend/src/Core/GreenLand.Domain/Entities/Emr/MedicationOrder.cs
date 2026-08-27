using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Medication history/prescribing record (spec §42). Deliberately its own entity rather than
/// routed through ClinicalOrder -- see PHASE_8_MEDICATIONS_BLUEPRINT.md §1. Does not carry any
/// interaction/dose-limit/duplicate-class safety checks (spec §44 explicitly forbids fabricating
/// pharmacological knowledge without a real drug knowledge base, which this project doesn't have).
/// </summary>
public sealed class MedicationOrder : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    /// <summary>Authoritative medication reference (policy §11); <see cref="MedicationName"/> and the strength/generic fields are display snapshots. Legacy rows predate the catalog.</summary>
    public Guid? MedicationDefinitionId { get; private set; }

    public string MedicationName { get; private set; } = null!;

    public string? GenericName { get; private set; }

    public string? Brand { get; private set; }

    public string? Strength { get; private set; }

    public string Dose { get; private set; } = null!;

    /// <summary>Structured dose value + catalog dose-unit reference (policy §18); <see cref="Dose"/> is the combined display snapshot.</summary>
    public decimal? DoseValue { get; private set; }

    public Guid? DoseUnitItemId { get; private set; }

    public MedicationRoute Route { get; private set; }

    /// <summary>Authoritative frequency reference (frequency catalog); <see cref="Frequency"/> is the snapshot.</summary>
    public Guid? FrequencyItemId { get; private set; }

    public string Frequency { get; private set; } = null!;

    public string? Duration { get; private set; }

    /// <summary>Structured duration in days (policy §18); <see cref="Duration"/> is the snapshot.</summary>
    public int? DurationDays { get; private set; }

    public string? Timing { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public string? Indication { get; private set; }

    /// <summary>Authoritative indication reference (DiagnosisDefinition); <see cref="Indication"/> is the snapshot/narrative.</summary>
    public Guid? IndicationDiagnosisId { get; private set; }

    /// <summary>Coded discontinuation reason (reason-discontinuation catalog, policy §15); the string field keeps the snapshot + free detail.</summary>
    public Guid? DiscontinuationReasonItemId { get; private set; }

    public Guid PrescriberId { get; private set; }

    public MedicationOrderStatus Status { get; private set; }

    public MedicationSource Source { get; private set; }

    public string? Instructions { get; private set; }

    public string? DiscontinuationReason { get; private set; }

    private MedicationOrder()
    {
    }

    public static MedicationOrder Create(
        Guid patientId,
        Guid encounterId,
        string medicationName,
        string dose,
        MedicationRoute route,
        string frequency,
        DateOnly startDate,
        Guid prescriberId,
        MedicationSource source,
        string? genericName = null,
        string? brand = null,
        string? strength = null,
        string? duration = null,
        string? timing = null,
        DateOnly? endDate = null,
        string? indication = null,
        string? instructions = null,
        Guid? medicationDefinitionId = null,
        decimal? doseValue = null,
        Guid? doseUnitItemId = null,
        Guid? frequencyItemId = null,
        int? durationDays = null,
        Guid? indicationDiagnosisId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (string.IsNullOrWhiteSpace(medicationName))
            throw new ArgumentException("Medication name is required.", nameof(medicationName));

        if (string.IsNullOrWhiteSpace(dose))
            throw new ArgumentException("Dose is required.", nameof(dose));

        if (string.IsNullOrWhiteSpace(frequency))
            throw new ArgumentException("Frequency is required.", nameof(frequency));

        if (prescriberId == Guid.Empty)
            throw new ArgumentException("Prescriber is required.", nameof(prescriberId));

        var order = new MedicationOrder
        {
            PatientId = patientId,
            EncounterId = encounterId,
            MedicationDefinitionId = medicationDefinitionId,
            MedicationName = medicationName.Trim(),
            DoseValue = doseValue,
            DoseUnitItemId = doseUnitItemId,
            FrequencyItemId = frequencyItemId,
            DurationDays = durationDays,
            IndicationDiagnosisId = indicationDiagnosisId,
            GenericName = string.IsNullOrWhiteSpace(genericName) ? null : genericName.Trim(),
            Brand = string.IsNullOrWhiteSpace(brand) ? null : brand.Trim(),
            Strength = string.IsNullOrWhiteSpace(strength) ? null : strength.Trim(),
            Dose = dose.Trim(),
            Route = route,
            Frequency = frequency.Trim(),
            Duration = string.IsNullOrWhiteSpace(duration) ? null : duration.Trim(),
            Timing = string.IsNullOrWhiteSpace(timing) ? null : timing.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            Indication = string.IsNullOrWhiteSpace(indication) ? null : indication.Trim(),
            PrescriberId = prescriberId,
            Status = MedicationOrderStatus.Active,
            Source = source,
            Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim(),
        };

        order.AddDomainEvent(new MedicationOrderPrescribedDomainEvent(order.Id, order.PatientId, order.EncounterId, order.MedicationName));

        return order;
    }

    public void Hold() => TransitionTo(MedicationOrderStatus.OnHold, MedicationOrderStatus.Active);

    public void Resume() => TransitionTo(MedicationOrderStatus.Active, MedicationOrderStatus.OnHold);

    public void Complete() => TransitionTo(MedicationOrderStatus.Completed, MedicationOrderStatus.Active, MedicationOrderStatus.OnHold);

    public void Discontinue(string reason, Guid? reasonItemId = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A discontinuation reason is required.", nameof(reason));

        if (Status is MedicationOrderStatus.Completed or MedicationOrderStatus.Discontinued or MedicationOrderStatus.Cancelled)
            throw new InvalidOperationException($"A medication order in status '{Status}' cannot be discontinued.");

        SetStatus(MedicationOrderStatus.Discontinued);
        DiscontinuationReason = reason.Trim();
        DiscontinuationReasonItemId = reasonItemId;
    }

    private void TransitionTo(MedicationOrderStatus target, params MedicationOrderStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
            throw new InvalidOperationException($"Cannot move a medication order from status '{Status}' to '{target}'.");

        SetStatus(target);
    }

    private void SetStatus(MedicationOrderStatus status)
    {
        var previousStatus = Status;
        Status = status;

        AddDomainEvent(new MedicationOrderStatusChangedDomainEvent(Id, PatientId, previousStatus, status));
    }
}
