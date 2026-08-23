using System.Text.Json;
using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>In-memory, per-test-instance cache. Round-trips values through JSON like the real Redis-backed service does, so tests catch serialization issues too.</summary>
public sealed class FakeCacheService : ICacheService
{
    private readonly Dictionary<string, (string Json, DateTimeOffset ExpiresAt)> _store = [];

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (!_store.TryGetValue(key, out var entry) || entry.ExpiresAt <= DateTimeOffset.UtcNow)
            return Task.FromResult(default(T));

        return Task.FromResult(JsonSerializer.Deserialize<T>(entry.Json));
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        _store[key] = (JsonSerializer.Serialize(value), DateTimeOffset.UtcNow.Add(expiration ?? TimeSpan.FromMinutes(10)));
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _store.Remove(key);
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        foreach (var key in _store.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList())
            _store.Remove(key);

        return Task.CompletedTask;
    }
}
