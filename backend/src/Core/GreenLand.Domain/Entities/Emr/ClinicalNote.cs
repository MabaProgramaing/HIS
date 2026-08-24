using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Immutable once it leaves Draft -- NoteText/StructuredDataJson can only be set while
/// Status == Draft. Every post-sign change is an additive ClinicalNoteAmendment child row, never
/// a mutation of this entity's own content (spec §23).
/// </summary>
public sealed class ClinicalNote : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public ClinicalNoteType NoteType { get; private set; }

    public Guid? TemplateVersionId { get; private set; }

    public string Title { get; private set; } = null!;

    public string NoteText { get; private set; } = null!;

    public string? StructuredDataJson { get; private set; }

    public ClinicalNoteStatus Status { get; private set; }

    public Guid Author { get; private set; }

    public DateTimeOffset AuthoredAt { get; private set; }

    public Guid? SignedBy { get; private set; }

    public DateTimeOffset? SignedAt { get; private set; }

    public Guid? CosignedBy { get; private set; }

    public DateTimeOffset? CosignedAt { get; private set; }

    public string? EnteredInErrorReason { get; private set; }

    private ClinicalNote()
    {
    }

    public static ClinicalNote Create(
        Guid patientId,
        Guid encounterId,
        ClinicalNoteType noteType,
        string title,
        string noteText,
        Guid author,
        DateTimeOffset authoredAt,
        Guid? templateVersionId = null,
        string? structuredDataJson = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        if (string.IsNullOrWhiteSpace(noteText))
            throw new ArgumentException("Note text is required.", nameof(noteText));

        if (author == Guid.Empty)
            throw new ArgumentException("Author is required.", nameof(author));

        return new ClinicalNote
        {
            PatientId = patientId,
            EncounterId = encounterId,
            NoteType = noteType,
            TemplateVersionId = templateVersionId,
            Title = title.Trim(),
            NoteText = noteText.Trim(),
            StructuredDataJson = structuredDataJson,
            Status = ClinicalNoteStatus.Draft,
            Author = author,
            AuthoredAt = authoredAt,
        };
    }

    public void UpdateDraftContent(string title, string noteText, string? structuredDataJson)
    {
        EnsureStatus(ClinicalNoteStatus.Draft, "update");

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        if (string.IsNullOrWhiteSpace(noteText))
            throw new ArgumentException("Note text is required.", nameof(noteText));

        Title = title.Trim();
        NoteText = noteText.Trim();
        StructuredDataJson = structuredDataJson;
    }

    public void Complete()
    {
        EnsureStatus(ClinicalNoteStatus.Draft, "complete");
        Status = ClinicalNoteStatus.Completed;
    }

    public void Sign(Guid signedBy, DateTimeOffset signedAt)
    {
        EnsureStatus(ClinicalNoteStatus.Completed, "sign");

        if (signedBy == Guid.Empty)
            throw new ArgumentException("Signer is required.", nameof(signedBy));

        Status = ClinicalNoteStatus.Signed;
        SignedBy = signedBy;
        SignedAt = signedAt;

        AddDomainEvent(new ClinicalNoteSignedDomainEvent(Id, PatientId, EncounterId, NoteType, signedAt));
    }

    public void Cosign(Guid cosignedBy, DateTimeOffset cosignedAt)
    {
        if (Status != ClinicalNoteStatus.Signed)
            throw new InvalidOperationException($"Cannot cosign a note in '{Status}' status; it must be Signed first.");

        if (cosignedBy == Guid.Empty)
            throw new ArgumentException("Cosigner is required.", nameof(cosignedBy));

        Status = ClinicalNoteStatus.Cosigned;
        CosignedBy = cosignedBy;
        CosignedAt = cosignedAt;
    }

    public void Amend(ClinicalNoteAmendmentType amendmentType)
    {
        if (Status is not ClinicalNoteStatus.Signed and not ClinicalNoteStatus.Cosigned
            and not ClinicalNoteStatus.Amended and not ClinicalNoteStatus.Corrected)
        {
            throw new InvalidOperationException($"Cannot amend a note in '{Status}' status; it must be finalized first.");
        }

        Status = amendmentType == ClinicalNoteAmendmentType.Correction
            ? ClinicalNoteStatus.Corrected
            : ClinicalNoteStatus.Amended;

        AddDomainEvent(new ClinicalNoteAmendedDomainEvent(Id, PatientId, EncounterId, amendmentType));
    }

    public void MarkEnteredInError(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to mark a note entered in error.", nameof(reason));

        Status = ClinicalNoteStatus.EnteredInError;
        EnteredInErrorReason = reason.Trim();
    }

    private void EnsureStatus(ClinicalNoteStatus required, string action)
    {
        if (Status != required)
            throw new InvalidOperationException($"Cannot {action} a note in '{Status}' status; it must be {required}.");
    }
}
