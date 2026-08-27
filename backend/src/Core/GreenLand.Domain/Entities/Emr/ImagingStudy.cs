using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Radiology/imaging study metadata and report (spec §38-40). Preserves DICOM Study/Series/
/// Instance identifiers when a real external source provides them (spec §77) via
/// StudyInstanceUid/SeriesInstanceUid/SopInstanceUid, but does not model the full DICOM
/// hierarchy or duplicate PACS functionality -- ExternalImageReference remains the placeholder
/// for a real PACS viewer URL/accession number. See PHASE_18_INTEROPERABILITY_BLUEPRINT.md §1 for
/// the full reasoning on what DICOM support this build does and doesn't include.
/// </summary>
public sealed class ImagingStudy : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid? ClinicalOrderId { get; private set; }

    /// <summary>Authoritative study reference (RadiologyStudyDefinition, policy §12); modality/body-part fields remain the display snapshot. Legacy rows predate the catalog.</summary>
    public Guid? RadiologyStudyDefinitionId { get; private set; }

    public ImagingModality Modality { get; private set; }

    public string BodyPart { get; private set; } = null!;

    public Laterality Laterality { get; private set; }

    public DateTimeOffset? RequestedAt { get; private set; }

    public DateTimeOffset? PerformedAt { get; private set; }

    public Guid OrderingProviderId { get; private set; }

    public string Indication { get; private set; } = null!;

    public ImagingStudyStatus Status { get; private set; }

    public Guid? RadiologistId { get; private set; }

    public string? Report { get; private set; }

    public string? Impression { get; private set; }

    public string? Findings { get; private set; }

    public Guid? RelatedDiagnosisId { get; private set; }

    public string? ExternalImageReference { get; private set; }

    public bool IsExternal { get; private set; }

    public string? SourceFacility { get; private set; }

    public string? StudyInstanceUid { get; private set; }

    public string? SeriesInstanceUid { get; private set; }

    public string? SopInstanceUid { get; private set; }

    private ImagingStudy()
    {
    }

    public static ImagingStudy Create(
        Guid patientId,
        ImagingModality modality,
        string bodyPart,
        Laterality laterality,
        Guid orderingProviderId,
        string indication,
        Guid? encounterId = null,
        Guid? clinicalOrderId = null,
        DateTimeOffset? requestedAt = null,
        Guid? relatedDiagnosisId = null,
        string? externalImageReference = null,
        bool isExternal = false,
        string? sourceFacility = null,
        string? studyInstanceUid = null,
        string? seriesInstanceUid = null,
        string? sopInstanceUid = null,
        Guid? radiologyStudyDefinitionId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(bodyPart))
            throw new ArgumentException("Body part is required.", nameof(bodyPart));

        if (orderingProviderId == Guid.Empty)
            throw new ArgumentException("Ordering provider is required.", nameof(orderingProviderId));

        if (string.IsNullOrWhiteSpace(indication))
            throw new ArgumentException("Indication is required.", nameof(indication));

        if (isExternal && string.IsNullOrWhiteSpace(sourceFacility))
            throw new ArgumentException("Source facility is required for an external study.", nameof(sourceFacility));

        if (!isExternal && (studyInstanceUid is not null || seriesInstanceUid is not null || sopInstanceUid is not null))
            throw new ArgumentException("DICOM identifiers can only be recorded for an external study.", nameof(isExternal));

        var study = new ImagingStudy
        {
            PatientId = patientId,
            EncounterId = encounterId,
            ClinicalOrderId = clinicalOrderId,
            RadiologyStudyDefinitionId = radiologyStudyDefinitionId,
            Modality = modality,
            BodyPart = bodyPart.Trim(),
            Laterality = laterality,
            OrderingProviderId = orderingProviderId,
            Indication = indication.Trim(),
            RequestedAt = requestedAt,
            Status = isExternal ? ImagingStudyStatus.Completed : ImagingStudyStatus.Ordered,
            RelatedDiagnosisId = relatedDiagnosisId,
            ExternalImageReference = string.IsNullOrWhiteSpace(externalImageReference) ? null : externalImageReference.Trim(),
            IsExternal = isExternal,
            SourceFacility = string.IsNullOrWhiteSpace(sourceFacility) ? null : sourceFacility.Trim(),
            StudyInstanceUid = string.IsNullOrWhiteSpace(studyInstanceUid) ? null : studyInstanceUid.Trim(),
            SeriesInstanceUid = string.IsNullOrWhiteSpace(seriesInstanceUid) ? null : seriesInstanceUid.Trim(),
            SopInstanceUid = string.IsNullOrWhiteSpace(sopInstanceUid) ? null : sopInstanceUid.Trim(),
        };

        study.AddDomainEvent(new ImagingStudyRecordedDomainEvent(study.Id, study.PatientId, study.Modality, study.BodyPart));

        return study;
    }

    public void ChangeStatus(ImagingStudyStatus status)
    {
        if (Status is ImagingStudyStatus.Cancelled)
            throw new InvalidOperationException("A cancelled study cannot change status.");

        Status = status;
    }

    public void RecordReport(Guid radiologistId, string report, string? impression, string? findings, DateTimeOffset performedAt)
    {
        if (Status is ImagingStudyStatus.Cancelled)
            throw new InvalidOperationException("Cannot record a report for a cancelled study.");

        if (string.IsNullOrWhiteSpace(report))
            throw new ArgumentException("Report is required.", nameof(report));

        RadiologistId = radiologistId;
        Report = report.Trim();
        Impression = string.IsNullOrWhiteSpace(impression) ? null : impression.Trim();
        Findings = string.IsNullOrWhiteSpace(findings) ? null : findings.Trim();
        PerformedAt = performedAt;
        Status = ImagingStudyStatus.Reported;

        AddDomainEvent(new ImagingStudyReportedDomainEvent(Id, PatientId, BodyPart));
    }
}
