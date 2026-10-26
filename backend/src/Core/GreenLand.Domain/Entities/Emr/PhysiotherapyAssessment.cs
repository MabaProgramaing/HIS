using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

public enum PhysiotherapyAssessmentKind
{
    Initial = 1,
    Reassessment = 2,
}

public enum PhysiotherapyAssessmentStatus
{
    /// <summary>Being written: saved as the therapist goes, changed freely, discarded rather than withdrawn.</summary>
    Draft = 1,

    /// <summary>Signed off by the therapist. Never edited again: a wrong one is marked entered in error.</summary>
    Final = 2,
}

/// <summary>
/// A physiotherapist's assessment of a patient: the subjective examination and pain (sites on the body chart),
/// the relevant history, the objective examination, and the analysis, goals and plan. A course of treatment
/// starts with an initial assessment and is followed by reassessments, each starting from the one before it,
/// so a change (pain, range of motion, strength) reads against the previous value.
///
/// The structured content is validated by the application against the fixed physiotherapy reference lists and
/// the reference catalogs, and stored as one versioned document. Values the chart already holds -- vital signs,
/// medications, allergies, Berg, Ashworth -- are read from their own records and never copied in.
/// </summary>
public sealed class PhysiotherapyAssessment : AuditableEntity
{
    /// <summary>Bumped when the content's shape changes, so a stored document is always read against its own version.</summary>
    public const int CurrentSchemaVersion = 1;

    public const int MaxReasonLength = 300;

    public Guid PatientId { get; private set; }

    /// <summary>The visit it was taken in (the open one when it was started); null outside a visit.</summary>
    public Guid? EncounterId { get; private set; }

    public PhysiotherapyAssessmentKind Kind { get; private set; }

    /// <summary>The final assessment a reassessment started from.</summary>
    public Guid? PreviousAssessmentId { get; private set; }

    public PhysiotherapyAssessmentStatus Status { get; private set; }

    public int SchemaVersion { get; private set; }

    public string ContentJson { get; private set; } = null!;

    public Guid AssessedBy { get; private set; }

    public DateTimeOffset AssessedAt { get; private set; }

    public DateTimeOffset? FinalizedAt { get; private set; }

    public Guid? FinalizedBy { get; private set; }

    public DateTimeOffset? EnteredInErrorAt { get; private set; }

    public Guid? EnteredInErrorBy { get; private set; }

    public Guid? EnteredInErrorReasonItemId { get; private set; }

    public string? EnteredInErrorReason { get; private set; }

    private PhysiotherapyAssessment()
    {
    }

    public bool IsEnteredInError => EnteredInErrorAt is not null;

    /// <summary>Starts a draft: an initial assessment, or a reassessment carrying the previous final one's content.</summary>
    public static PhysiotherapyAssessment Start(
        Guid patientId, Guid? encounterId, Guid? previousAssessmentId, string contentJson, Guid assessedBy, DateTimeOffset assessedAt)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (assessedBy == Guid.Empty)
            throw new ArgumentException("Assessor is required.", nameof(assessedBy));

        if (string.IsNullOrWhiteSpace(contentJson))
            throw new ArgumentException("The assessment content is required.", nameof(contentJson));

        return new PhysiotherapyAssessment
        {
            PatientId = patientId,
            EncounterId = encounterId,
            PreviousAssessmentId = previousAssessmentId,
            Kind = previousAssessmentId is null ? PhysiotherapyAssessmentKind.Initial : PhysiotherapyAssessmentKind.Reassessment,
            Status = PhysiotherapyAssessmentStatus.Draft,
            SchemaVersion = CurrentSchemaVersion,
            ContentJson = contentJson,
            AssessedBy = assessedBy,
            AssessedAt = assessedAt,
        };
    }

    public void SaveDraft(string contentJson)
    {
        if (Status != PhysiotherapyAssessmentStatus.Draft)
            throw new InvalidOperationException("A final assessment cannot be changed. Start a reassessment instead.");

        if (string.IsNullOrWhiteSpace(contentJson))
            throw new ArgumentException("The assessment content is required.", nameof(contentJson));

        ContentJson = contentJson;
        SchemaVersion = CurrentSchemaVersion;
    }

    public void Finalize(Guid by, DateTimeOffset at)
    {
        if (Status != PhysiotherapyAssessmentStatus.Draft)
            throw new InvalidOperationException("The assessment is already final.");

        Status = PhysiotherapyAssessmentStatus.Final;
        FinalizedAt = at;
        FinalizedBy = by;
        AddDomainEvent(new PhysiotherapyAssessmentFinalizedDomainEvent(Id, PatientId, Kind, EncounterId));
    }

    public void MarkEnteredInError(Guid by, DateTimeOffset at, Guid reasonItemId, string reason)
    {
        if (Status != PhysiotherapyAssessmentStatus.Final)
            throw new InvalidOperationException("Only a final assessment is withdrawn; a draft is discarded.");

        if (IsEnteredInError)
            throw new InvalidOperationException("This assessment is already marked entered in error.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        EnteredInErrorAt = at;
        EnteredInErrorBy = by;
        EnteredInErrorReasonItemId = reasonItemId;
        EnteredInErrorReason = reason.Length > MaxReasonLength ? reason[..MaxReasonLength] : reason;
    }
}
