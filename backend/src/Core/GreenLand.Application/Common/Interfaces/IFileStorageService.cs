namespace GreenLand.Application.Common.Interfaces;

public sealed record FileStorageResult(string StoragePath, long FileSizeBytes, string Sha256Hash);

/// <summary>Stores uploaded binary content outside the database, keyed by an opaque storage path the
/// caller persists and later hands back to read or delete the file. <see cref="SaveAsync"/>'s category
/// namespaces files by feature (e.g. "hr/employee-documents", "emr/clinical-documents") so different
/// modules never collide on disk. Entities only ever hold the storage path (spec §57), never a
/// filesystem path or provider-specific detail, so the concrete backend can change later without
/// touching domain code; <see cref="ProviderName"/> is what document records stamp for provenance.</summary>
public interface IFileStorageService
{
    string ProviderName { get; }

    Task<FileStorageResult> SaveAsync(Stream content, string fileName, string category, CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default);

    Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default);
}
