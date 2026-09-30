using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A governed patient education document (spec §31).
///
/// <para>
/// <b>Not the same thing as the instruction sheet §13 already produces.</b> That one is generated
/// from the structured order and catalogue every time it is asked for; this is a document the
/// hospital wrote, approved and version-controlled — a leaflet about warfarin, or about
/// anticoagulants as a class. A generated sheet has no version to record; a governed leaflet must
/// have one, because "which leaflet did the patient get" is a question somebody asks after the fact.
/// </para>
///
/// <para>
/// The stable identity is the medication (or class) plus the language. What it actually says lives
/// in <see cref="PatientLeafletVersion"/>, the same split <see cref="CompoundingFormula"/> and
/// <see cref="OncologyProtocol"/> already use, so revising a leaflet never rewrites the one a patient
/// was handed last month.
/// </para>
/// </summary>
public sealed class PatientLeaflet : AuditableEntity
{
    /// <summary>The medication this leaflet is about. Null when it is written for a whole class.</summary>
    public Guid? MedicationConceptId { get; private set; }

    /// <summary>The therapeutic class it covers ("therapeutic-class" catalog). Null when it names one medicine.</summary>
    public Guid? TherapeuticClassItemId { get; private set; }

    /// <summary>
    /// Which language it is written in. Reuses <see cref="CounselingLanguage"/> rather than a second
    /// list, because the whole point is to hand over a leaflet in the language the counselling was
    /// given in, and two enumerations of "which language" would eventually disagree.
    /// </summary>
    public CounselingLanguage Language { get; private set; }

    public string Title { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private PatientLeaflet()
    {
    }

    public static PatientLeaflet Create(
        CounselingLanguage language,
        string title,
        Guid? medicationConceptId = null,
        Guid? therapeuticClassItemId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("A leaflet needs a title.", nameof(title));

        // A leaflet about nothing in particular cannot be selected for a dispense, and a leaflet
        // about both a medicine and a class is two leaflets pretending to be one.
        if (medicationConceptId is null && therapeuticClassItemId is null)
            throw new ArgumentException("A leaflet is about a medication or a therapeutic class.", nameof(medicationConceptId));

        if (medicationConceptId is not null && therapeuticClassItemId is not null)
        {
            throw new ArgumentException(
                "A leaflet is about a medication or a class, not both. A class leaflet already covers its medicines.",
                nameof(therapeuticClassItemId));
        }

        // An interpreted conversation has no written language, so there is nothing to hand over in
        // it (spec §13, §31).
        if (language is CounselingLanguage.Interpreted)
            throw new ArgumentException("A leaflet is written in a language, not through an interpreter.", nameof(language));

        return new PatientLeaflet
        {
            MedicationConceptId = medicationConceptId,
            TherapeuticClassItemId = therapeuticClassItemId,
            Language = language,
            Title = title.Trim(),
            IsActive = true,
        };
    }

    public void Rename(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("A leaflet needs a title.", nameof(title));

        Title = title.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>
    /// How specific this leaflet is. A leaflet about one medicine beats one about its class, the
    /// same ordering the substitution rules use for the same reason.
    /// </summary>
    public int Specificity => MedicationConceptId is not null ? 2 : 1;
}

/// <summary>
/// One approved revision of a patient leaflet (spec §31).
///
/// <para>
/// Only a published version may be handed over, and once published nothing about it changes — a new
/// version is created instead. That is what lets a counselling record from last month name the exact
/// document the patient actually received.
/// </para>
/// </summary>
public sealed class PatientLeafletVersion : AuditableEntity
{
    public Guid PatientLeafletId { get; private set; }

    public int Version { get; private set; }

    public FormulaVersionStatus Status { get; private set; }

    /// <summary>
    /// The document itself, as a HIS-092 attachment classified
    /// <see cref="PharmacyAttachmentClassification.CounselingMaterial"/>. The bytes, the hash and the
    /// malware scan are that machinery's business; this row says which of them is approved.
    /// </summary>
    public Guid? PharmacyAttachmentId { get; private set; }

    /// <summary>What changed in this revision. Genuine narrative.</summary>
    public string? Summary { get; private set; }

    public Guid? PublishedByUserId { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateTimeOffset? RetiredAt { get; private set; }

    private PatientLeafletVersion()
    {
    }

    public static PatientLeafletVersion CreateDraft(Guid patientLeafletId, int version, string? summary = null)
    {
        if (patientLeafletId == Guid.Empty)
            throw new ArgumentException("A version belongs to a leaflet.", nameof(patientLeafletId));

        if (version < 1)
            throw new ArgumentException("Version must be at least 1.", nameof(version));

        return new PatientLeafletVersion
        {
            PatientLeafletId = patientLeafletId,
            Version = version,
            Status = FormulaVersionStatus.Draft,
            Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim(),
        };
    }

    /// <summary>Attaches the document. Only a draft may be changed; that is what publishing means.</summary>
    public void AttachDocument(Guid pharmacyAttachmentId)
    {
        if (Status is not FormulaVersionStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' leaflet version is immutable. Create a new version instead.");

        if (pharmacyAttachmentId == Guid.Empty)
            throw new ArgumentException("A document is required.", nameof(pharmacyAttachmentId));

        PharmacyAttachmentId = pharmacyAttachmentId;
    }

    public void UpdateDraft(string? summary)
    {
        if (Status is not FormulaVersionStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' leaflet version is immutable. Create a new version instead.");

        Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
    }

    /// <summary>
    /// Approves it for handing over. A version with no document is a title and a promise, so it
    /// cannot be published — the one check that stops a pharmacist "handing over" nothing.
    /// </summary>
    public void Publish(Guid publishedByUserId, DateTimeOffset publishedAt)
    {
        if (Status is not FormulaVersionStatus.Draft)
            throw new InvalidOperationException($"A '{Status}' leaflet version cannot be published.");

        if (PharmacyAttachmentId is null)
            throw new InvalidOperationException("A leaflet version cannot be published without its document.");

        Status = FormulaVersionStatus.Published;
        PublishedByUserId = publishedByUserId;
        PublishedAt = publishedAt;
    }

    /// <summary>Withdraws it. Never deleted: a patient was handed this, and the record has to resolve.</summary>
    public void Retire(DateTimeOffset retiredAt)
    {
        if (Status is not FormulaVersionStatus.Published)
            throw new InvalidOperationException($"A '{Status}' leaflet version cannot be retired.");

        Status = FormulaVersionStatus.Retired;
        RetiredAt = retiredAt;
    }

    public bool IsHandOverable => Status is FormulaVersionStatus.Published;
}
