using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// Metadata for an uploaded clinical file (spec §55-57). Only covers document types with no
/// existing structured home -- X-ray/CT/MRI/Ultrasound/radiology already live on ImagingStudy,
/// lab on LaboratoryResult, pathology on PathologyReport, operative/procedure/discharge notes on
/// ClinicalNote, referral/consultation documents on Referral/Consultation (Phase 15 blueprint §1
/// explains why, citing the spec's own "do not treat an X-ray as an ordinary random attachment"
/// instruction). File bytes never touch this entity or the database -- IFileStorageService owns
/// them, StorageKey is the opaque reference back to them (spec §57's storage abstraction).
/// </summary>
public sealed class ClinicalDocument : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public ClinicalDocumentType DocumentType { get; private set; }

    public string FileName { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long FileSizeBytes { get; private set; }

    public string Checksum { get; private set; } = null!;

    public string StorageProvider { get; private set; } = null!;

    public string StorageKey { get; private set; } = null!;

    public DateOnly? DocumentDate { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public Guid UploadedBy { get; private set; }

    public string? SourceFacility { get; private set; }

    public string? SourceProvider { get; private set; }

    public string? Department { get; private set; }

    public string? Description { get; private set; }

    public DocumentConfidentialityLevel ConfidentialityLevel { get; private set; }

    public Guid? DiagnosisId { get; private set; }

    public string? RelatedEntityType { get; private set; }

    public Guid? RelatedEntityId { get; private set; }

    public DocumentVerificationStatus VerificationStatus { get; private set; }

    public Guid? VerifiedBy { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    private ClinicalDocument()
    {
    }

    public static ClinicalDocument Create(
        Guid patientId,
        ClinicalDocumentType documentType,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string checksum,
        string storageProvider,
        string storageKey,
        Guid uploadedBy,
        DateTimeOffset uploadedAt,
        Guid? encounterId = null,
        DateOnly? documentDate = null,
        string? sourceFacility = null,
        string? sourceProvider = null,
        string? department = null,
        string? description = null,
        DocumentConfidentialityLevel confidentialityLevel = DocumentConfidentialityLevel.Normal,
        Guid? diagnosisId = null,
        string? relatedEntityType = null,
        Guid? relatedEntityId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.", nameof(fileName));

        if (string.IsNullOrWhiteSpace(contentType))
            throw new ArgumentException("Content type is required.", nameof(contentType));

        if (fileSizeBytes <= 0)
            throw new ArgumentException("File size must be positive.", nameof(fileSizeBytes));

        if (string.IsNullOrWhiteSpace(checksum))
            throw new ArgumentException("Checksum is required.", nameof(checksum));

        if (string.IsNullOrWhiteSpace(storageProvider))
            throw new ArgumentException("Storage provider is required.", nameof(storageProvider));

        if (string.IsNullOrWhiteSpace(storageKey))
            throw new ArgumentException("Storage key is required.", nameof(storageKey));

        if (uploadedBy == Guid.Empty)
            throw new ArgumentException("Uploader is required.", nameof(uploadedBy));

        var document = new ClinicalDocument
        {
            PatientId = patientId,
            EncounterId = encounterId,
            DocumentType = documentType,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            FileSizeBytes = fileSizeBytes,
            Checksum = checksum.Trim(),
            StorageProvider = storageProvider.Trim(),
            StorageKey = storageKey.Trim(),
            DocumentDate = documentDate,
            UploadedAt = uploadedAt,
            UploadedBy = uploadedBy,
            SourceFacility = string.IsNullOrWhiteSpace(sourceFacility) ? null : sourceFacility.Trim(),
            SourceProvider = string.IsNullOrWhiteSpace(sourceProvider) ? null : sourceProvider.Trim(),
            Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            ConfidentialityLevel = confidentialityLevel,
            DiagnosisId = diagnosisId,
            RelatedEntityType = string.IsNullOrWhiteSpace(relatedEntityType) ? null : relatedEntityType.Trim(),
            RelatedEntityId = relatedEntityId,
            VerificationStatus = DocumentVerificationStatus.Unverified,
        };

        document.AddDomainEvent(new ClinicalDocumentUploadedDomainEvent(document.Id, document.PatientId, document.DocumentType, document.FileName));

        return document;
    }

    public void Verify(Guid verifiedBy, DateTimeOffset verifiedAt)
    {
        if (VerificationStatus == DocumentVerificationStatus.Verified)
            throw new InvalidOperationException("This document has already been verified.");

        if (verifiedBy == Guid.Empty)
            throw new ArgumentException("A verifier is required.", nameof(verifiedBy));

        VerificationStatus = DocumentVerificationStatus.Verified;
        VerifiedBy = verifiedBy;
        VerifiedAt = verifiedAt;

        AddDomainEvent(new ClinicalDocumentVerifiedDomainEvent(Id, PatientId));
    }
}
