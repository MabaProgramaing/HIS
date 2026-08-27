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

    public void UpdateFindings(decimal? score, string? interpretation, string findings, string? notes)
    {
        if (string.IsNullOrWhiteSpace(findings))
            throw new ArgumentException("Findings are required.", nameof(findings));

        Score = score;
        Interpretation = string.IsNullOrWhiteSpace(interpretation) ? null : interpretation.Trim();
        Findings = findings.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}
