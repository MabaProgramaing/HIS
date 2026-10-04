using System.Collections.Concurrent;
using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace GreenLand.Infrastructure.Services;

public sealed class CacheService(
    IDistributedCache distributedCache,
    IConnectionMultiplexer redis,
    ILogger<CacheService> logger) : ICacheService
{
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Cache keys whose unreadable entry has already been reported, so a deployment that invalidates a
    /// hundred thousand entries does not write a hundred thousand identical log lines (HIS-164).
    ///
    /// <para>
    /// <b>Static on purpose.</b> This service is registered <c>Scoped</c>, so an instance field would dedupe
    /// nothing at all -- every request would get a fresh set and log again.
    /// </para>
    ///
    /// <para>
    /// <b>Capped on purpose.</b> An unbounded set keyed by cache keys is a memory leak, and it would be a leak
    /// introduced by the fix for a deployment problem -- the worst possible provenance. Past the cap the
    /// deduplication degrades to logging again rather than growing without limit, which is the right way round.
    /// </para>
    /// </summary>
    private static readonly ConcurrentDictionary<string, byte> ReportedUnreadableKeys = new(StringComparer.Ordinal);

    private const int MaxReportedKeys = 1024;

    /// <summary>
    /// Reads a cached value, treating an entry this process cannot deserialise as a <b>miss</b> rather than as
    /// an exception (HIS-164).
    ///
    /// <para>
    /// <b>Why that is not merely defensive.</b> The entry and the type that reads it are versioned separately:
    /// the bytes were written by the code that was deployed when they were written, and are read by the code
    /// deployed now. Change a cached DTO's shape -- rename a property, tighten a type, drop a nullable -- and
    /// every read of a stale entry threw, on a path whose entire purpose is to be faster than the source it
    /// caches. The endpoint stayed down until the TTL ran out, which no amount of redeploying shortens.
    /// </para>
    ///
    /// <para>
    /// A miss is the honest answer: the value this process asked for is not in the cache. The caller then does
    /// what it does on any miss -- reads the source and writes the entry back in the new shape, which repairs
    /// the key as a side effect of using it.
    /// </para>
    /// </summary>
    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var bytes = await distributedCache.GetAsync(key, cancellationToken);

        if (bytes is null)
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(bytes);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            // NotSupportedException as well as JsonException: System.Text.Json raises it for a payload that
            // parses as JSON but cannot become T at all, which is exactly the shape-change case.
            await EvictUnreadableEntryAsync(key, cancellationToken);

            if (ReportedUnreadableKeys.Count < MaxReportedKeys && ReportedUnreadableKeys.TryAdd(key, 0))
            {
                logger.LogWarning(
                    exception,
                    "Cache entry {CacheKey} could not be read as {CacheValueType} and was evicted; serving this "
                    + "request from the source. This is expected once per key after a deployment that changes a "
                    + "cached shape, and is a bug if it keeps happening",
                    key, typeof(T).Name);
            }

            return default;
        }
    }

    /// <summary>
    /// Drops the entry the reader could not use. Most callers overwrite it on the next <see cref="SetAsync"/>
    /// anyway, so this is for the ones that read a key they never write -- and it means a key is repaired even
    /// if the request that found it fails for some unrelated reason.
    /// </summary>
    private async Task EvictUnreadableEntryAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await distributedCache.RemoveAsync(key, cancellationToken);
        }
        catch (Exception exception)
        {
            // Deliberately broad, and deliberately swallowed. This runs inside the recovery path for a cache
            // read, and the one thing that path must not do is turn a cache problem into a failed request --
            // which is the defect being fixed, reintroduced one line lower.
            logger.LogWarning(
                exception, "Could not evict the unreadable cache entry {CacheKey}; it will expire on its TTL", key);
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value);

        await distributedCache.SetAsync(key, bytes, new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiration ?? DefaultExpiration
        }, cancellationToken);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        distributedCache.RemoveAsync(key, cancellationToken);

    public async Task RemoveByPrefixAsync(string prefix, CancellationToken cancellationToken = default)
    {
        var server = redis.GetServer(redis.GetEndPoints()[0]);
        var database = redis.GetDatabase();

        // IDistributedCache prefixes every key with the SqlServer/Redis cache instance name is
        // not used here, so keys are stored as-is under "{prefix}*".
        await foreach (var key in server.KeysAsync(pattern: $"{prefix}*").WithCancellation(cancellationToken))
        {
            await database.KeyDeleteAsync(key);
        }
    }
}
