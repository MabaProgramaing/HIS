using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>In-memory stand-in for IFileStorageService, so handler tests don't touch real disk.</summary>
public sealed class FakeFileStorageService : IFileStorageService
{
    private readonly Dictionary<string, byte[]> _store = [];

    public string ProviderName => "Fake";

    public async Task<string> SaveAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);

        var storageKey = Guid.NewGuid().ToString("N");
        _store[storageKey] = buffer.ToArray();

        return storageKey;
    }

    public Task<Stream> ReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        if (!_store.TryGetValue(storageKey, out var bytes))
            throw new FileNotFoundException($"Stored document '{storageKey}' was not found.");

        return Task.FromResult<Stream>(new MemoryStream(bytes));
    }
}
