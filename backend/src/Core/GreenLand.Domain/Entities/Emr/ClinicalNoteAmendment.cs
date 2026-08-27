using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The only way a finalized ClinicalNote's displayed content changes over time -- an additive
/// child row, never a mutation of the parent note's own NoteText (spec §23, §81).
/// </summary>
public sealed class ClinicalNoteAmendment : AuditableEntity
{
    public Guid ClinicalNoteId { get; private set; }

    public ClinicalNoteAmendmentType AmendmentType { get; private set; }

    public string AmendedText { get; private set; } = null!;

    public string Reason { get; private set; } = null!;

    public Guid AmendedBy { get; private set; }

    public DateTimeOffset AmendedAt { get; private set; }

    private ClinicalNoteAmendment()
    {
    }

    public static ClinicalNoteAmendment Create(
        Guid clinicalNoteId, ClinicalNoteAmendmentType amendmentType, string amendedText, string reason, Guid amendedBy, DateTimeOffset amendedAt)
    {
        if (clinicalNoteId == Guid.Empty)
            throw new ArgumentException("Clinical note is required.", nameof(clinicalNoteId));

        if (string.IsNullOrWhiteSpace(amendedText))
            throw new ArgumentException("Amended text is required.", nameof(amendedText));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        if (amendedBy == Guid.Empty)
            throw new ArgumentException("Amending user is required.", nameof(amendedBy));

        return new ClinicalNoteAmendment
        {
            ClinicalNoteId = clinicalNoteId,
            AmendmentType = amendmentType,
            AmendedText = amendedText.Trim(),
            Reason = reason.Trim(),
            AmendedBy = amendedBy,
            AmendedAt = amendedAt,
        };
    }
}
