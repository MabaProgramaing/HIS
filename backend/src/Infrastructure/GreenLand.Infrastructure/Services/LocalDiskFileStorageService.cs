using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace GreenLand.Infrastructure.Services;

/// <summary>
/// Local-disk implementation of IFileStorageService -- the honest, deployable-today backend for
/// this environment. Swapping in real cloud object storage later means adding one new class that
/// implements the same interface and changing the DI registration; nothing above this layer
/// changes (spec §57's storage abstraction).
/// </summary>
public sealed class LocalDiskFileStorageService(IOptions<FileStorageSettings> options) : IFileStorageService
{
    public string ProviderName => "LocalDisk";

    public async Task<string> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName);
        var now = DateTimeOffset.UtcNow;
        var storageKey = Path.Combine(now.Year.ToString(), now.Month.ToString("D2"), $"{Guid.NewGuid():N}{extension}");

        var fullPath = ResolvePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var fileStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write);
        await content.CopyToAsync(fileStream, cancellationToken);

        return storageKey.Replace('\\', '/');
    }

    public Task<Stream> ReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolvePath(storageKey);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Stored document '{storageKey}' was not found.", fullPath);

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read);
        return Task.FromResult(stream);
    }

    private string ResolvePath(string storageKey)
    {
        var rootPath = options.Value.RootPath;
        var basePath = Path.IsPathRooted(rootPath) ? rootPath : Path.Combine(Directory.GetCurrentDirectory(), rootPath);

        return Path.Combine(basePath, storageKey);
    }
}
