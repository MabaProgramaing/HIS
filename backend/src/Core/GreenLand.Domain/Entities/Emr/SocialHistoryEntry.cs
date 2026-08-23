using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

public sealed class SocialHistoryEntry : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public SocialHistoryCategory Category { get; private set; }

    public string Detail { get; private set; } = null!;

    public DateTimeOffset RecordedAt { get; private set; }

    private SocialHistoryEntry()
    {
    }

    public static SocialHistoryEntry Create(Guid patientId, SocialHistoryCategory category, string detail, DateTimeOffset recordedAt)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(detail))
            throw new ArgumentException("Detail is required.", nameof(detail));

        var entry = new SocialHistoryEntry
        {
            PatientId = patientId,
            Category = category,
            Detail = detail.Trim(),
            RecordedAt = recordedAt,
        };

        entry.AddDomainEvent(new SocialHistoryEntryAddedDomainEvent(entry.Id, entry.PatientId, entry.Category));

        return entry;
    }
}
