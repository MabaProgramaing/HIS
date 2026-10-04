using GreenLand.Domain.Common;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The clinical-finding layer of the three-layer separation required by spec §16 — this row is
/// the actual clinical record and survives independently of any body-map UI. Status transitions
/// are recorded, never deleted (spec §15), mirroring Problem's status-not-deletion rule.
/// </summary>
public sealed class AnatomicalFinding : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid AnatomicalStructureId { get; private set; }

    public Laterality Laterality { get; private set; }

    public string? Position { get; private set; }

    public string? Surface { get; private set; }

    public string? Depth { get; private set; }

    public FindingCategory FindingCategory { get; private set; }

    /// <summary>
    /// What was found, as typed. Kept because a hospital will always meet something the catalog has
    /// not got a term for yet, and because the findings recorded before this was reference data still
    /// have to display.
    /// </summary>
    public string FindingType { get; private set; } = null!;

    /// <summary>
    /// What was found, as a catalog entry ("finding-type"). This is the one that makes the finding
    /// findable: "fracture", "Fracture" and "kasr" are one finding type to a clinician and three to a
    /// query, and "show me every patient with a fracture" is a question the ward actually asks
    /// (structured-data policy; spec §7).
    /// </summary>
    public Guid? FindingTypeItemId { get; private set; }

    public string Description { get; private set; } = null!;

    /// <summary>
    /// Pain at the site on the 0-10 numeric rating scale, where the finding is an injury or anything
    /// else a clinician scores pain for. A number rather than a word ("moderate") so it can be trended
    /// visit to visit -- a rehabilitation hospital's whole question is whether it is going down.
    /// </summary>
    public int? PainScore { get; private set; }

    /// <summary>Swelling at the site: yes, no, or not assessed (null).</summary>
    public bool? Swelling { get; private set; }

    /// <summary>
    /// Range of motion at the site, as a catalog entry ("range-of-motion": full, mildly / moderately /
    /// severely limited, none). Reference data rather than text for the same reason the finding type
    /// is: it is compared across visits and counted across patients.
    /// </summary>
    public Guid? RangeOfMotionItemId { get; private set; }

    public string? ClinicianNotes { get; private set; }

    public FindingSeverity Severity { get; private set; }

    public FindingClinicalStatus ClinicalStatus { get; private set; }

    public FindingVerificationStatus VerificationStatus { get; private set; }

    public ClinicalCode? Code { get; private set; }

    public Guid? SuspectedDiagnosisId { get; private set; }

    public Guid? ConfirmedDiagnosisId { get; private set; }

    public DateOnly? OnsetDate { get; private set; }

    public DateOnly? ResolutionDate { get; private set; }

    public Guid? Author { get; private set; }

    private AnatomicalFinding()
    {
    }

    public static AnatomicalFinding Create(
        Guid patientId,
        Guid anatomicalStructureId,
        Laterality laterality,
        FindingCategory findingCategory,
        string findingType,
        string description,
        FindingSeverity severity,
        FindingVerificationStatus verificationStatus,
        Guid? encounterId = null,
        string? position = null,
        string? surface = null,
        string? depth = null,
        string? clinicianNotes = null,
        ClinicalCode? code = null,
        DateOnly? onsetDate = null,
        Guid? author = null,
        Guid? findingTypeItemId = null,
        int? painScore = null,
        bool? swelling = null,
        Guid? rangeOfMotionItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (anatomicalStructureId == Guid.Empty)
            throw new ArgumentException("Anatomical structure is required.", nameof(anatomicalStructureId));

        if (string.IsNullOrWhiteSpace(findingType))
            throw new ArgumentException("Finding type is required.", nameof(findingType));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        if (painScore is < 0 or > 10)
            throw new ArgumentOutOfRangeException(nameof(painScore), painScore, "Pain score is 0-10 on the numeric rating scale.");

        if (rangeOfMotionItemId == Guid.Empty)
            throw new ArgumentException("Range of motion must name a catalog entry or be left empty.", nameof(rangeOfMotionItemId));

        var finding = new AnatomicalFinding
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AnatomicalStructureId = anatomicalStructureId,
            Laterality = laterality,
            Position = string.IsNullOrWhiteSpace(position) ? null : position.Trim(),
            Surface = string.IsNullOrWhiteSpace(surface) ? null : surface.Trim(),
            Depth = string.IsNullOrWhiteSpace(depth) ? null : depth.Trim(),
            FindingCategory = findingCategory,
            FindingType = findingType.Trim(),
            FindingTypeItemId = findingTypeItemId,
            Description = description.Trim(),
            PainScore = painScore,
            Swelling = swelling,
            RangeOfMotionItemId = rangeOfMotionItemId,
            ClinicianNotes = string.IsNullOrWhiteSpace(clinicianNotes) ? null : clinicianNotes.Trim(),
            Severity = severity,
            ClinicalStatus = FindingClinicalStatus.Active,
            VerificationStatus = verificationStatus,
            Code = code,
            OnsetDate = onsetDate,
            Author = author,
        };

        finding.AddDomainEvent(new AnatomicalFindingRecordedDomainEvent(finding.Id, finding.PatientId, finding.FindingType));

        return finding;
    }

    public void ChangeStatus(FindingClinicalStatus status, DateOnly? resolutionDate = null)
    {
        if (status == FindingClinicalStatus.Resolved && resolutionDate is null)
            throw new ArgumentException("A resolution date is required when marking a finding resolved.", nameof(resolutionDate));

        var previousStatus = ClinicalStatus;
        ClinicalStatus = status;
        ResolutionDate = status == FindingClinicalStatus.Resolved ? resolutionDate : ResolutionDate;

        AddDomainEvent(new AnatomicalFindingStatusChangedDomainEvent(Id, PatientId, previousStatus, status));
    }

    public void LinkDiagnoses(Guid? suspectedDiagnosisId, Guid? confirmedDiagnosisId)
    {
        SuspectedDiagnosisId = suspectedDiagnosisId;
        ConfirmedDiagnosisId = confirmedDiagnosisId;

        if (confirmedDiagnosisId is not null)
            VerificationStatus = FindingVerificationStatus.Confirmed;
    }
}
