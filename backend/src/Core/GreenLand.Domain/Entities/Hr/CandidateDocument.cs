using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A CV or supporting attachment uploaded for a <see cref="Candidate"/>. Mirrors the storage shape of <see cref="EmployeeDocument"/> (real SHA-256 integrity hash) but stays a separate lean table since candidates are not yet employees and don't need the verification/versioning workflow.</summary>
public sealed class CandidateDocument : AuditableEntity
{
    public Guid CandidateId { get; private set; }

    public CandidateDocumentType DocumentType { get; private set; }

    public string FileName { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long FileSizeBytes { get; private set; }

    public string StoragePath { get; private set; } = null!;

    public string Sha256Hash { get; private set; } = null!;

    private CandidateDocument()
    {
    }

    public static CandidateDocument Create(
        Guid candidateId, CandidateDocumentType documentType, string fileName, string contentType,
        long fileSizeBytes, string storagePath, string sha256Hash)
    {
        if (candidateId == Guid.Empty)
            throw new ArgumentException("Candidate is required.", nameof(candidateId));

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.", nameof(fileName));

        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("Storage path is required.", nameof(storagePath));

        if (string.IsNullOrWhiteSpace(sha256Hash))
            throw new ArgumentException("File hash is required.", nameof(sha256Hash));

        return new CandidateDocument
        {
            CandidateId = candidateId,
            DocumentType = documentType,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            FileSizeBytes = fileSizeBytes,
            StoragePath = storagePath,
            Sha256Hash = sha256Hash
        };
    }
}
