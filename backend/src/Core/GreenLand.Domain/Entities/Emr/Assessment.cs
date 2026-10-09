using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Generic, coded structured clinical assessment (spec Phase 6 title, "Assessments"). AssessmentType
/// is free text rather than a closed enum -- unlike ClinicalNoteType, the real-world vocabulary of
/// assessment instruments (fall risk, nutritional screening, pain assessment, ...) is not fixed and
/// varies by facility; a specific scored-instrument framework with per-question forms is a deferred
/// gap, see PHASE_6_ALLERGIES_VITALS_ASSESSMENTS_BLUEPRINT.md §1.
/// </summary>
public sealed class Assessment : AuditableEntity
{
    public const int MaxReasonLength = 300;

    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    /// <summary>Coded assessment type ("assessment-type" catalog, policy §16); <see cref="AssessmentType"/> keeps the text snapshot.</summary>
    public Guid? AssessmentTypeItemId { get; private set; }

    public string AssessmentType { get; private set; } = null!;

    public decimal? Score { get; private set; }

    public string? Interpretation { get; private set; }

    public string Findings { get; private set; } = null!;

    public string? Notes { get; private set; }

    public Guid AssessedBy { get; private set; }

    public DateTimeOffset AssessedAt { get; private set; }

    /// <summary>The assessment this one corrects (it was marked entered in error when this one was recorded).</summary>
    public Guid? CorrectsAssessmentId { get; private set; }

    /// <summary>Set when the assessment was marked entered in error; it no longer counts anywhere.</summary>
    public DateTimeOffset? EnteredInErrorAt { get; private set; }

    public Guid? EnteredInErrorBy { get; private set; }

    /// <summary>Coded reason ("reason-entered-in-error" catalog); <see cref="EnteredInErrorReason"/> keeps the text snapshot.</summary>
    public Guid? EnteredInErrorReasonItemId { get; private set; }

    public string? EnteredInErrorReason { get; private set; }

    private Assessment()
    {
    }

    public static Assessment Create(
        Guid patientId,
        string assessmentType,
        string findings,
        Guid assessedBy,
        DateTimeOffset assessedAt,
        Guid? encounterId = null,
        decimal? score = null,
        string? interpretation = null,
        string? notes = null,
        Guid? assessmentTypeItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(assessmentType))
            throw new ArgumentException("Assessment type is required.", nameof(assessmentType));

        if (string.IsNullOrWhiteSpace(findings))
            throw new ArgumentException("Findings are required.", nameof(findings));

        if (assessedBy == Guid.Empty)
            throw new ArgumentException("Assessor is required.", nameof(assessedBy));

        var assessment = new Assessment
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AssessmentTypeItemId = assessmentTypeItemId,
            AssessmentType = assessmentType.Trim(),
            Score = score,
            Interpretation = string.IsNullOrWhiteSpace(interpretation) ? null : interpretation.Trim(),
            Findings = findings.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            AssessedBy = assessedBy,
            AssessedAt = assessedAt,
        };

        assessment.AddDomainEvent(new AssessmentRecordedDomainEvent(assessment.Id, assessment.PatientId, assessment.AssessmentType));

        return assessment;
    }

    /// <summary>
    /// Marks the assessment as entered in error. Like a vital-signs reading it is never rewritten: it stays
    /// visible with its coded reason and no longer counts; a correction is a new assessment that says what
    /// it replaces (<see cref="CreateCorrection"/>).
    /// </summary>
    public void MarkEnteredInError(Guid by, DateTimeOffset at, Guid reasonItemId, string reason)
    {
        if (EnteredInErrorAt is not null)
            throw new InvalidOperationException("This assessment is already marked as entered in error.");

        if (by == Guid.Empty)
            throw new ArgumentException("The clinician is required.", nameof(by));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        var text = reason.Trim();
        EnteredInErrorAt = at;
        EnteredInErrorBy = by;
        EnteredInErrorReasonItemId = reasonItemId;
        EnteredInErrorReason = text.Length > MaxReasonLength ? text[..MaxReasonLength] : text;
    }

    /// <summary>The corrected assessment: same patient, visit, instrument and assessment time, new result.</summary>
    public Assessment CreateCorrection(Guid assessedBy, decimal? score, string? interpretation, string findings, string? notes)
    {
        if (EnteredInErrorAt is not null)
            throw new InvalidOperationException("An assessment entered in error cannot be corrected; correct its replacement instead.");

        var correction = Create(PatientId, AssessmentType, findings, assessedBy, AssessedAt, EncounterId, score, interpretation, notes, AssessmentTypeItemId);
        correction.CorrectsAssessmentId = Id;
        return correction;
    }
}
