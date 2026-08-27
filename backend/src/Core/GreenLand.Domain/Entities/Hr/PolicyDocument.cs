using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A real, uploaded HR policy document (spec §160 "HR Policy Assistant" -- the content repository that
/// feature needs before it can answer anything without hallucinating). Deliberately not tied to any other
/// aggregate; a standalone library HR curates directly. <see cref="IsActive"/> lets a superseded policy be
/// retired without deleting the historical file, mirroring <see cref="TrainingCourse"/>'s activate/deactivate
/// convention -- deactivated documents are excluded from what the AI Policy Assistant is grounded in.
/// </summary>
public sealed class PolicyDocument : AuditableEntity
{
    public string Title { get; private set; } = null!;

    public string? Category { get; private set; }

    public string FileName { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long FileSizeBytes { get; private set; }

    public string StoragePath { get; private set; } = null!;

    public string Sha256Hash { get; private set; } = null!;

    public bool IsActive { get; private set; }

    private PolicyDocument()
    {
    }

    public static PolicyDocument Create(
        string title, string? category, string fileName, string contentType, long fileSizeBytes, string storagePath, string sha256Hash)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.", nameof(fileName));

        if (string.IsNullOrWhiteSpace(storagePath))
            throw new ArgumentException("Storage path is required.", nameof(storagePath));

        if (string.IsNullOrWhiteSpace(sha256Hash))
            throw new ArgumentException("File hash is required.", nameof(sha256Hash));

        return new PolicyDocument
        {
            Title = title.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? null : category.Trim(),
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            FileSizeBytes = fileSizeBytes,
            StoragePath = storagePath,
            Sha256Hash = sha256Hash,
            IsActive = true
        };
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
