using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The one deliberate exception to Phase 16's "use common clinical entities" rule (spec §67:
/// "Pregnancy data must not be forced into ordinary generic encounter fields"). Only the episode
/// itself lives here -- gravidity/parity, EDD, status, how it concluded. Antenatal-visit-level
/// detail (fetal observations, antenatal history) reuses Encounter/Assessment/ClinicalNote, same
/// as every other specialty's documentation needs (see PHASE_16_SPECIALTY_EXTENSIONS_BLUEPRINT.md).
/// </summary>
public sealed class PregnancyRecord : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public DateOnly? LastMenstrualPeriodDate { get; private set; }

    public DateOnly EstimatedDueDate { get; private set; }

    public int Gravidity { get; private set; }

    public int Parity { get; private set; }

    public PregnancyStatus Status { get; private set; }

    public DateOnly? ConcludedDate { get; private set; }

    public string? Outcome { get; private set; }

    public string? Notes { get; private set; }

    private PregnancyRecord()
    {
    }

    public static PregnancyRecord Create(
        Guid patientId,
        DateOnly estimatedDueDate,
        int gravidity,
        int parity,
        DateOnly? lastMenstrualPeriodDate = null,
        string? notes = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (gravidity < 1)
            throw new ArgumentException("Gravidity must be at least 1 for an active pregnancy.", nameof(gravidity));

        if (parity < 0)
            throw new ArgumentException("Parity cannot be negative.", nameof(parity));

        var record = new PregnancyRecord
        {
            PatientId = patientId,
            LastMenstrualPeriodDate = lastMenstrualPeriodDate,
            EstimatedDueDate = estimatedDueDate,
            Gravidity = gravidity,
            Parity = parity,
            Status = PregnancyStatus.Active,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        record.AddDomainEvent(new PregnancyRecordCreatedDomainEvent(record.Id, record.PatientId, record.EstimatedDueDate));

        return record;
    }

    public void Conclude(PregnancyStatus status, DateOnly concludedDate, string? outcome)
    {
        if (Status != PregnancyStatus.Active)
            throw new InvalidOperationException($"Cannot conclude a pregnancy record already in status '{Status}'.");

        if (status == PregnancyStatus.Active)
            throw new ArgumentException("A pregnancy can only be concluded into a terminal status.", nameof(status));

        Status = status;
        ConcludedDate = concludedDate;
        Outcome = string.IsNullOrWhiteSpace(outcome) ? null : outcome.Trim();

        AddDomainEvent(new PregnancyRecordConcludedDomainEvent(Id, PatientId, status, Outcome));
    }
}
