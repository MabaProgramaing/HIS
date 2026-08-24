namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Storage abstraction for clinical file bytes (spec §57) -- clinical entities only ever hold a
/// StorageKey, never a filesystem path or provider-specific detail, so the concrete backend can
/// change later without touching domain code. No delete method: this codebase never hard-deletes
/// (AuditableEntity.IsDeleted is the universal soft-delete convention), so there is nothing yet
/// that needs one.
/// </summary>
public interface IFileStorageService
{
    string ProviderName { get; }

    Task<string> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default);

    Task<Stream> ReadAsync(string storageKey, CancellationToken cancellationToken = default);
}
