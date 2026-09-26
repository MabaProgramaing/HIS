using System.Security.Cryptography;
using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>In-memory stand-in for IFileStorageService, so handler tests don't touch real disk.</summary>
public sealed class FakeFileStorageService : IFileStorageService
{
    private readonly Dictionary<string, byte[]> _store = [];

    public string ProviderName => "Fake";

    public async Task<FileStorageResult> SaveAsync(Stream content, string fileName, string category, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);

        var bytes = buffer.ToArray();
        var storagePath = $"{category}/{Guid.NewGuid():N}";
        _store[storagePath] = bytes;

        return new FileStorageResult(storagePath, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    public Task<Stream> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        if (!_store.TryGetValue(storagePath, out var bytes))
            throw new FileNotFoundException($"Stored document '{storagePath}' was not found.");

        return Task.FromResult<Stream>(new MemoryStream(bytes));
    }

    /// <summary>
    /// Rewrites the bytes behind the store’s back, without touching the record that describes them
    /// (HIS-092). The only way to test that a download notices a file which changed under its record.
    /// </summary>
    public Task OverwriteAsync(string storagePath, byte[] bytes)
    {
        _store[storagePath] = bytes;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        _store.Remove(storagePath);
        return Task.CompletedTask;
    }
}
