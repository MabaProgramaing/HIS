using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// A laboratory result row (spec §35-37). A correction never mutates an existing Final result --
/// <see cref="CreateCorrection"/> produces a new row with Status=Corrected and CorrectsResultId
/// pointing back at the original, which is left exactly as first entered (same never-silently-
/// rewrite-history principle as ClinicalNoteAmendment, just modeled as a linked new row here since
/// a "corrected result" is itself a first-class result rather than a child annotation).
/// </summary>
public sealed class LaboratoryResult : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid ClinicalOrderId { get; private set; }

    public LaboratoryDomain Domain { get; private set; }

    /// <summary>Authoritative test reference (LabTestDefinition, policy §12); <see cref="TestName"/> and <see cref="Unit"/> are display snapshots. Legacy rows predate the catalog.</summary>
    public Guid? LabTestDefinitionId { get; private set; }

    public string TestName { get; private set; } = null!;

    public string? Panel { get; private set; }

    public string? SpecimenInfo { get; private set; }

    public DateTimeOffset? CollectedAt { get; private set; }

    public DateTimeOffset? ResultedAt { get; private set; }

    public decimal? NumericResult { get; private set; }

    public string? TextResult { get; private set; }

    public string? Unit { get; private set; }

    public string? ReferenceRange { get; private set; }

    public bool AbnormalFlag { get; private set; }

    public bool CriticalFlag { get; private set; }

    public string? Interpretation { get; private set; }

    public LaboratoryResultStatus Status { get; private set; }

    public string? PerformingLaboratory { get; private set; }

    public Guid? VerifiedBy { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public string? Comments { get; private set; }

    public Guid? CorrectsResultId { get; private set; }

    public Guid? CriticalAcknowledgedBy { get; private set; }

    public DateTimeOffset? CriticalAcknowledgedAt { get; private set; }

    private LaboratoryResult()
    {
    }

    public static LaboratoryResult Create(
        Guid patientId,
        Guid clinicalOrderId,
        LaboratoryDomain domain,
        string testName,
        string? panel = null,
        string? specimenInfo = null,
        DateTimeOffset? collectedAt = null,
        DateTimeOffset? resultedAt = null,
        decimal? numericResult = null,
        string? textResult = null,
        string? unit = null,
        string? referenceRange = null,
        bool abnormalFlag = false,
        bool criticalFlag = false,
        string? interpretation = null,
        string? performingLaboratory = null,
        string? comments = null,
        Guid? labTestDefinitionId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (clinicalOrderId == Guid.Empty)
            throw new ArgumentException("Clinical order is required.", nameof(clinicalOrderId));

        if (string.IsNullOrWhiteSpace(testName))
            throw new ArgumentException("Test name is required.", nameof(testName));

        var result = new LaboratoryResult
        {
            PatientId = patientId,
            ClinicalOrderId = clinicalOrderId,
            Domain = domain,
            LabTestDefinitionId = labTestDefinitionId,
            TestName = testName.Trim(),
            Panel = string.IsNullOrWhiteSpace(panel) ? null : panel.Trim(),
            SpecimenInfo = string.IsNullOrWhiteSpace(specimenInfo) ? null : specimenInfo.Trim(),
            CollectedAt = collectedAt,
            ResultedAt = resultedAt,
            NumericResult = numericResult,
            TextResult = string.IsNullOrWhiteSpace(textResult) ? null : textResult.Trim(),
            Unit = string.IsNullOrWhiteSpace(unit) ? null : unit.Trim(),
            ReferenceRange = string.IsNullOrWhiteSpace(referenceRange) ? null : referenceRange.Trim(),
            AbnormalFlag = abnormalFlag,
            CriticalFlag = criticalFlag,
            Interpretation = string.IsNullOrWhiteSpace(interpretation) ? null : interpretation.Trim(),
            Status = LaboratoryResultStatus.Preliminary,
            PerformingLaboratory = string.IsNullOrWhiteSpace(performingLaboratory) ? null : performingLaboratory.Trim(),
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
        };

        result.AddDomainEvent(new LaboratoryResultRecordedDomainEvent(result.Id, result.PatientId, result.TestName, result.CriticalFlag));

        return result;
    }

    public void Verify(Guid verifiedBy, DateTimeOffset verifiedAt)
    {
        if (Status != LaboratoryResultStatus.Preliminary)
            throw new InvalidOperationException($"Only a Preliminary result can be verified (current status: '{Status}').");

        Status = LaboratoryResultStatus.Final;
        VerifiedBy = verifiedBy;
        VerifiedAt = verifiedAt;
    }

    public LaboratoryResult CreateCorrection(
        decimal? numericResult, string? textResult, bool abnormalFlag, bool criticalFlag, string? interpretation, string? comments, Guid verifiedBy, DateTimeOffset resultedAt)
    {
        if (Status != LaboratoryResultStatus.Final)
            throw new InvalidOperationException($"Only a Final result can be corrected (current status: '{Status}').");

        var correction = new LaboratoryResult
        {
            PatientId = PatientId,
            ClinicalOrderId = ClinicalOrderId,
            Domain = Domain,
            TestName = TestName,
            Panel = Panel,
            SpecimenInfo = SpecimenInfo,
            CollectedAt = CollectedAt,
            ResultedAt = resultedAt,
            NumericResult = numericResult,
            TextResult = string.IsNullOrWhiteSpace(textResult) ? null : textResult.Trim(),
            Unit = Unit,
            ReferenceRange = ReferenceRange,
            AbnormalFlag = abnormalFlag,
            CriticalFlag = criticalFlag,
            Interpretation = string.IsNullOrWhiteSpace(interpretation) ? null : interpretation.Trim(),
            Status = LaboratoryResultStatus.Corrected,
            PerformingLaboratory = PerformingLaboratory,
            VerifiedBy = verifiedBy,
            VerifiedAt = resultedAt,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            CorrectsResultId = Id,
        };

        correction.AddDomainEvent(new LaboratoryResultRecordedDomainEvent(correction.Id, correction.PatientId, correction.TestName, correction.CriticalFlag));

        return correction;
    }

    public void AcknowledgeCritical(Guid acknowledgedBy, DateTimeOffset acknowledgedAt)
    {
        if (!CriticalFlag)
            throw new InvalidOperationException("Only a result flagged critical can be acknowledged.");

        if (CriticalAcknowledgedAt is not null)
            throw new InvalidOperationException("This critical result has already been acknowledged.");

        CriticalAcknowledgedBy = acknowledgedBy;
        CriticalAcknowledgedAt = acknowledgedAt;

        AddDomainEvent(new CriticalLabResultAcknowledgedDomainEvent(Id, PatientId, TestName));
    }
}
