namespace GreenLand.Application.Common.Interfaces;

public sealed record FileStorageResult(string StoragePath, long FileSizeBytes, string Sha256Hash);

/// <summary>Stores uploaded binary content outside the database, keyed by an opaque storage path the
/// caller persists and later hands back to read or delete the file. <see cref="Category"/> namespaces
/// files by feature (e.g. "hr/employee-documents") so different modules never collide on disk.</summary>
public interface IFileStorageService
{
    Task<FileStorageResult> SaveAsync(Stream content, string fileName, string category, CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default);

    Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default);
}
