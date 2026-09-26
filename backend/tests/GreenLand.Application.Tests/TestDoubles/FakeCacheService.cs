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

        try
        {
            return Task.FromResult(JsonSerializer.Deserialize<T>(entry.Json));
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            // An entry this reader cannot use is a miss, exactly as the real CacheService now answers
            // (HIS-164). The point of this double is to behave like the thing it stands in for -- one that
            // threw where production returns null would hand a test the wrong answer about production.
            _store.Remove(key);

            return Task.FromResult(default(T));
        }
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
