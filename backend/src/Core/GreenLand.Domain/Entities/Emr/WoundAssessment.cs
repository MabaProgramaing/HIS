using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One point-in-time wound assessment (spec §32) -- longitudinal tracking means a series of these
/// over time, not one mutable wound record, so there is no Update method (same append-only
/// philosophy as IntakeOutputRecord). Clinical images are a documented gap -- no file-storage
/// infrastructure exists in this codebase yet (that's Phase 15).
/// </summary>
public sealed class WoundAssessment : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid? AnatomicalStructureId { get; private set; }

    public Laterality Laterality { get; private set; }

    public string Location { get; private set; } = null!;

    /// <summary>Coded wound type ("wound-type" catalog, policy §16); <see cref="WoundType"/> keeps the text snapshot.</summary>
    public Guid? WoundTypeItemId { get; private set; }

    public string WoundType { get; private set; } = null!;

    public decimal? LengthCm { get; private set; }

    public decimal? WidthCm { get; private set; }

    public decimal? DepthCm { get; private set; }

    /// <summary>Coded wound stage ("wound-stage" catalog, policy §16); <see cref="Stage"/> keeps the text snapshot.</summary>
    public Guid? StageItemId { get; private set; }

    public string? Stage { get; private set; }

    public string? Appearance { get; private set; }

    public string? Exudate { get; private set; }

    public string? Odor { get; private set; }

    public string? SurroundingSkin { get; private set; }

    public int? Pain { get; private set; }

    public string? Treatment { get; private set; }

    public string? Dressing { get; private set; }

    public DateOnly? FollowUpDate { get; private set; }

    public Guid AssessedBy { get; private set; }

    public DateTimeOffset AssessedAt { get; private set; }

    private WoundAssessment()
    {
    }

    public static WoundAssessment Create(
        Guid patientId,
        string location,
        string woundType,
        Guid assessedBy,
        DateTimeOffset assessedAt,
        Guid? encounterId = null,
        Guid? anatomicalStructureId = null,
        Laterality laterality = Laterality.NotApplicable,
        decimal? lengthCm = null,
        decimal? widthCm = null,
        decimal? depthCm = null,
        string? stage = null,
        string? appearance = null,
        string? exudate = null,
        string? odor = null,
        string? surroundingSkin = null,
        int? pain = null,
        string? treatment = null,
        string? dressing = null,
        DateOnly? followUpDate = null,
        Guid? woundTypeItemId = null,
        Guid? stageItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(location))
            throw new ArgumentException("Location is required.", nameof(location));

        if (string.IsNullOrWhiteSpace(woundType))
            throw new ArgumentException("Wound type is required.", nameof(woundType));

        if (assessedBy == Guid.Empty)
            throw new ArgumentException("Assessor is required.", nameof(assessedBy));

        if (pain is < 0 or > 10)
            throw new ArgumentException("Pain score must be between 0 and 10.", nameof(pain));

        var assessment = new WoundAssessment
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AnatomicalStructureId = anatomicalStructureId,
            Laterality = laterality,
            Location = location.Trim(),
            WoundTypeItemId = woundTypeItemId,
            WoundType = woundType.Trim(),
            LengthCm = lengthCm,
            WidthCm = widthCm,
            DepthCm = depthCm,
            StageItemId = stageItemId,
            Stage = string.IsNullOrWhiteSpace(stage) ? null : stage.Trim(),
            Appearance = string.IsNullOrWhiteSpace(appearance) ? null : appearance.Trim(),
            Exudate = string.IsNullOrWhiteSpace(exudate) ? null : exudate.Trim(),
            Odor = string.IsNullOrWhiteSpace(odor) ? null : odor.Trim(),
            SurroundingSkin = string.IsNullOrWhiteSpace(surroundingSkin) ? null : surroundingSkin.Trim(),
            Pain = pain,
            Treatment = string.IsNullOrWhiteSpace(treatment) ? null : treatment.Trim(),
            Dressing = string.IsNullOrWhiteSpace(dressing) ? null : dressing.Trim(),
            FollowUpDate = followUpDate,
            AssessedBy = assessedBy,
            AssessedAt = assessedAt,
        };

        assessment.AddDomainEvent(new WoundAssessmentRecordedDomainEvent(assessment.Id, assessment.PatientId, assessment.Location));

        return assessment;
    }
}
