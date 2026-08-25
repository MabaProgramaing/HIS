using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One append-only investigation log entry against a <see cref="Grievance"/> (spec §81's "Investigation"). No state of its own -- it is the real history, never overwritten.</summary>
public sealed class GrievanceInvestigationNote : AuditableEntity
{
    public Guid GrievanceId { get; private set; }

    public string Note { get; private set; } = null!;

    public string RecordedBy { get; private set; } = null!;

    public DateTimeOffset RecordedAt { get; private set; }

    private GrievanceInvestigationNote()
    {
    }

    public static GrievanceInvestigationNote Create(Guid grievanceId, string note, string recordedBy, DateTimeOffset recordedAt)
    {
        if (grievanceId == Guid.Empty)
            throw new ArgumentException("Grievance is required.", nameof(grievanceId));

        if (string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("Note is required.", nameof(note));

        if (string.IsNullOrWhiteSpace(recordedBy))
            throw new ArgumentException("Recorded-by is required.", nameof(recordedBy));

        return new GrievanceInvestigationNote
        {
            GrievanceId = grievanceId,
            Note = note.Trim(),
            RecordedBy = recordedBy.Trim(),
            RecordedAt = recordedAt
        };
    }
}
