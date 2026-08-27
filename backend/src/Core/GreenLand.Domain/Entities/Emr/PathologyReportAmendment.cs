using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>Additive-only correction row -- mirrors ClinicalNoteAmendment exactly (spec §41 "maintain version history for corrected pathology reports").</summary>
public sealed class PathologyReportAmendment : AuditableEntity
{
    public Guid PathologyReportId { get; private set; }

    public string AmendedText { get; private set; } = null!;

    public string Reason { get; private set; } = null!;

    public Guid AmendedBy { get; private set; }

    public DateTimeOffset AmendedAt { get; private set; }

    private PathologyReportAmendment()
    {
    }

    public static PathologyReportAmendment Create(Guid pathologyReportId, string amendedText, string reason, Guid amendedBy, DateTimeOffset amendedAt)
    {
        if (pathologyReportId == Guid.Empty)
            throw new ArgumentException("Pathology report is required.", nameof(pathologyReportId));

        if (string.IsNullOrWhiteSpace(amendedText))
            throw new ArgumentException("Amended text is required.", nameof(amendedText));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        if (amendedBy == Guid.Empty)
            throw new ArgumentException("Amender is required.", nameof(amendedBy));

        return new PathologyReportAmendment
        {
            PathologyReportId = pathologyReportId,
            AmendedText = amendedText.Trim(),
            Reason = reason.Trim(),
            AmendedBy = amendedBy,
            AmendedAt = amendedAt,
        };
    }
}
