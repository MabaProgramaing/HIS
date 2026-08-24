using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One uploaded employee document (spec §93). OCR, e-signature, and cryptographic digital signatures
/// are out of scope until a real provider is chosen -- <see cref="Sha256Hash"/> stands in as a real,
/// verifiable integrity check on the stored file. <see cref="RelatedEntityType"/>/<see cref="RelatedEntityId"/>
/// let other modules (e.g. a signed contract PDF) attach through this same table instead of building a
/// second file-storage mechanism.
/// </summary>
public sealed class EmployeeDocument : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public DocumentType DocumentType { get; private set; }

    public string? DocumentNumber { get; private set; }

    public DateOnly? IssueDate { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public string? Issuer { get; private set; }

    public string? Country { get; private set; }

    public int Version { get; private set; }

    public Guid? SupersedesDocumentId { get; private set; }

    public bool IsCurrentVersion { get; private set; }

    public DocumentVerificationStatus VerificationStatus { get; private set; }

    public string? VerifiedBy { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public string? VerificationNotes { get; private set; }

    public ConfidentialityLevel ConfidentialityLevel { get; private set; }

    public string FileName { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long FileSizeBytes { get; private set; }

    public string StoragePath { get; private set; } = null!;

    public string Sha256Hash { get; private set; } = null!;

    public string? RelatedEntityType { get; private set; }

    public Guid? RelatedEntityId { get; private set; }

    private EmployeeDocument()
    {
    }

    public static EmployeeDocument Create(
        Guid employeeId,
        DocumentType documentType,
        string? documentNumber,
        DateOnly? issueDate,
        DateOnly? expiryDate,
        string? issuer,
        string? country,
        ConfidentialityLevel confidentialityLevel,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string storagePath,
        string sha256Hash,
        string? relatedEntityType,
        Guid? relatedEntityId,
        int version = 1,
        Guid? supersedesDocumentId = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.", nameof(fileName));

        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("Storage path is required.", nameof(storagePath));

        if (string.IsNullOrWhiteSpace(sha256Hash))
            throw new ArgumentException("File hash is required.", nameof(sha256Hash));

        if (expiryDate is not null && issueDate is not null && expiryDate < issueDate)
            throw new ArgumentException("Expiry date cannot be before the issue date.", nameof(expiryDate));

        return new EmployeeDocument
        {
            EmployeeId = employeeId,
            DocumentType = documentType,
            DocumentNumber = string.IsNullOrWhiteSpace(documentNumber) ? null : documentNumber.Trim(),
            IssueDate = issueDate,
            ExpiryDate = expiryDate,
            Issuer = string.IsNullOrWhiteSpace(issuer) ? null : issuer.Trim(),
            Country = string.IsNullOrWhiteSpace(country) ? null : country.Trim(),
            Version = version,
            SupersedesDocumentId = supersedesDocumentId,
            IsCurrentVersion = true,
            VerificationStatus = DocumentVerificationStatus.Pending,
            ConfidentialityLevel = confidentialityLevel,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            FileSizeBytes = fileSizeBytes,
            StoragePath = storagePath,
            Sha256Hash = sha256Hash,
            RelatedEntityType = string.IsNullOrWhiteSpace(relatedEntityType) ? null : relatedEntityType.Trim(),
            RelatedEntityId = relatedEntityId
        };
    }

    public void Verify(DocumentVerificationStatus status, string verifiedBy, DateTimeOffset verifiedAt, string? notes)
    {
        if (status == DocumentVerificationStatus.Pending)
            throw new ArgumentException("A document can only be moved to Verified or Rejected.", nameof(status));

        if (string.IsNullOrWhiteSpace(verifiedBy))
            throw new ArgumentException("Verified-by is required.", nameof(verifiedBy));

        VerificationStatus = status;
        VerifiedBy = verifiedBy.Trim();
        VerifiedAt = verifiedAt;
        VerificationNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void MarkSuperseded() => IsCurrentVersion = false;
}
