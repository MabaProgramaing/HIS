using System.Security.Cryptography;
using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GreenLand.Infrastructure.Services;

/// <summary>Disk-backed file storage. Files are never served directly (no static file middleware) --
/// every read goes through a controller action that enforces the same authorization/permission checks
/// as the rest of the API, since uploaded HR documents can be confidential.</summary>
public sealed class LocalFileStorageService(IOptions<StorageSettings> options, IHostEnvironment environment) : IFileStorageService
{
    // "LocalDisk" matches the StorageProvider value already stamped on clinical documents uploaded
    // by the previous disk-backed implementation.
    public string ProviderName => "LocalDisk";


    private string RootPath
    {
        get
        {
            var configuredPath = options.Value.RootPath;
            return Path.IsPathRooted(configuredPath) ? configuredPath : Path.Combine(environment.ContentRootPath, configuredPath);
        }
    }

    public async Task<FileStorageResult> SaveAsync(Stream content, string fileName, string category, CancellationToken cancellationToken = default)
    {
        var safeFileName = Path.GetFileName(fileName);
        var extension = Path.GetExtension(safeFileName);
        var storedFileName = $"{Guid.CreateVersion7()}{extension}";

        var categoryDirectory = Path.Combine([RootPath, .. category.Split('/', StringSplitOptions.RemoveEmptyEntries)]);
        Directory.CreateDirectory(categoryDirectory);

        var fullPath = Path.Combine(categoryDirectory, storedFileName);

        await using (var fileStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write))
        {
            await content.CopyToAsync(fileStream, cancellationToken);
        }

        string hashHex;

        await using (var readStream = File.OpenRead(fullPath))
        {
            var hashBytes = await SHA256.HashDataAsync(readStream, cancellationToken);
            hashHex = Convert.ToHexStringLower(hashBytes);
        }

        var fileSizeBytes = new FileInfo(fullPath).Length;
        var storagePath = string.Join('/', category.Split('/', StringSplitOptions.RemoveEmptyEntries).Append(storedFileName));

        return new FileStorageResult(storagePath, fileSizeBytes, hashHex);
    }

    public Task<Stream> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolvePath(storagePath);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException("The stored file could not be found.", storagePath);

        Stream stream = File.OpenRead(fullPath);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolvePath(storagePath);

        if (File.Exists(fullPath))
            File.Delete(fullPath);

        return Task.CompletedTask;
    }

    private string ResolvePath(string storagePath) =>
        Path.Combine([RootPath, .. storagePath.Split('/', StringSplitOptions.RemoveEmptyEntries)]);
}
