using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Append-only fluid balance observation (spec §31) -- no Update, a wrong entry gets a new corrected entry, matching the paper-flowsheet convention.</summary>
public sealed class IntakeOutputRecord : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public IntakeOutputType Type { get; private set; }

    /// <summary>Coded I/O category ("io-category" catalog, policy §16); <see cref="Category"/> keeps the text snapshot.</summary>
    public Guid? CategoryItemId { get; private set; }

    public string Category { get; private set; } = null!;

    public decimal AmountMl { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public Guid RecordedBy { get; private set; }

    public string? Notes { get; private set; }

    private IntakeOutputRecord()
    {
    }

    public static IntakeOutputRecord Create(
        Guid patientId, Guid encounterId, IntakeOutputType type, string category, decimal amountMl, Guid recordedBy, DateTimeOffset recordedAt, string? notes = null, Guid? categoryItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Category is required.", nameof(category));

        if (amountMl < 0)
            throw new ArgumentException("Amount cannot be negative.", nameof(amountMl));

        if (recordedBy == Guid.Empty)
            throw new ArgumentException("Recorder is required.", nameof(recordedBy));

        var record = new IntakeOutputRecord
        {
            PatientId = patientId,
            EncounterId = encounterId,
            Type = type,
            CategoryItemId = categoryItemId,
            Category = category.Trim(),
            AmountMl = amountMl,
            RecordedAt = recordedAt,
            RecordedBy = recordedBy,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        record.AddDomainEvent(new IntakeOutputRecordedDomainEvent(record.Id, record.PatientId, record.Type, record.AmountMl));

        return record;
    }
}
