using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The physiotherapy assessment taken when a visit is opened: subjective examination (present history, SOCRATE
/// pain assessment), past, family, personal, medical, social and functional history, the objective examination,
/// the ICF analysis, goals, treatment plan and home programme. The structured content is validated by the
/// application and stored whole as one document; one assessment per visit.
/// </summary>
public sealed class PhysiotherapyAssessment : AuditableEntity
{
    /// <summary>Bumped when the content's shape changes, so a stored document is always read against its own version.</summary>
    public const int CurrentSchemaVersion = 1;

    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public int SchemaVersion { get; private set; }

    public string ContentJson { get; private set; } = null!;

    public Guid AssessedBy { get; private set; }

    public DateTimeOffset AssessedAt { get; private set; }

    private PhysiotherapyAssessment()
    {
    }

    public static PhysiotherapyAssessment Record(Guid patientId, Guid encounterId, string contentJson, Guid assessedBy, DateTimeOffset assessedAt)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("The visit is required.", nameof(encounterId));

        if (assessedBy == Guid.Empty)
            throw new ArgumentException("Assessor is required.", nameof(assessedBy));

        if (string.IsNullOrWhiteSpace(contentJson))
            throw new ArgumentException("The assessment content is required.", nameof(contentJson));

        return new PhysiotherapyAssessment
        {
            PatientId = patientId,
            EncounterId = encounterId,
            SchemaVersion = CurrentSchemaVersion,
            ContentJson = contentJson,
            AssessedBy = assessedBy,
            AssessedAt = assessedAt,
        };
    }
}
