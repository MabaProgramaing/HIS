using GreenLand.Domain.Common;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Emr;

public sealed class PastMedicalHistoryEntry : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public string Condition { get; private set; } = null!;

    public ClinicalCode? Code { get; private set; }

    public DateOnly? OnsetDate { get; private set; }

    public string? Notes { get; private set; }

    public HistoryEntryStatus Status { get; private set; }

    private PastMedicalHistoryEntry()
    {
    }

    public static PastMedicalHistoryEntry Create(
        Guid patientId, string condition, ClinicalCode? code = null, DateOnly? onsetDate = null, string? notes = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(condition))
            throw new ArgumentException("Condition is required.", nameof(condition));

        var entry = new PastMedicalHistoryEntry
        {
            PatientId = patientId,
            Condition = condition.Trim(),
            Code = code,
            OnsetDate = onsetDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = HistoryEntryStatus.Active,
        };

        entry.AddDomainEvent(new PastMedicalHistoryEntryAddedDomainEvent(entry.Id, entry.PatientId, entry.Condition));

        return entry;
    }
}
