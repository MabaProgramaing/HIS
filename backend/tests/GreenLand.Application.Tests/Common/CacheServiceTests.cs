using System.Text;
using System.Text.Json;
using GreenLand.Infrastructure.Services;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Tests.Common;

/// <summary>
/// A cache entry and the type that reads it are versioned separately (HIS-164): the bytes were written by
/// whatever was deployed when they were written, and are read by what is deployed now.
///
/// <para>
/// So a cached DTO that changes shape — a renamed property, a tightened type, a nullable dropped — used to
/// make every read of a stale entry <b>throw</b>, on a path whose entire purpose is to be faster than the
/// source it caches. The endpoint stayed down <b>until the TTL ran out</b>, which no amount of redeploying
/// shortens. These tests pin the honest answer instead: the value this process asked for is not in the cache,
/// so that is a miss.
/// </para>
/// </summary>
public class CacheServiceTests
{
    private readonly FakeDistributedCache _cache = new();
    private readonly CapturingLogger<CacheService> _logger = new();

    // The multiplexer is only reached by RemoveByPrefixAsync, which needs a live Redis server and is not
    // exercised here. The constructor only captures it.
    private CacheService CreateService() => new(_cache, null!, _logger);

    /// <summary>
    /// A key nothing else in this process has used.
    ///
    /// <para>
    /// Needed because the "log once per key" set is <b>static</b>, and it has to be: the service is registered
    /// <c>Scoped</c>, so an instance field would dedupe nothing. That is the right call in production and it
    /// makes a shared literal key here an order-dependent test -- whichever test ran first would be the only
    /// one to see a log line. <b>Unique keys rather than a reset hook</b>: a test-only way to clear process
    /// state is a second code path through the thing under test.
    /// </para>
    /// </summary>
    private static string Key(string name) => $"{name}:{Guid.NewGuid():N}";

    private sealed record OldShape(string Name, int Count);

    private sealed record NewShape(string Name, Guid Count);

    [Fact]
    public async Task AnEntryWrittenInAnIncompatibleShape_IsAMissAndNotAnException()
    {
        // THE case. The entry is perfectly good JSON written by a previous deployment; `Count` was an int and
        // is now a Guid, so nothing about these bytes can become a NewShape.
        var key = Key("kpi:dashboard");
        var service = CreateService();

        await service.SetAsync(key, new OldShape("Ward A", 7), TimeSpan.FromMinutes(10));

        var value = await service.GetAsync<NewShape>(key);

        Assert.Null(value);
    }

    [Fact]
    public async Task AnEntryThatIsNotEvenJson_IsAMissAndNotAnException()
    {
        // The other route to the same place: a truncated write, or a value somebody put into Redis by hand.
        var key = Key("kpi:dashboard");
        var service = CreateService();

        _cache.Store[key] = Encoding.UTF8.GetBytes("{\"Name\":\"Ward A\",\"Cou");

        Assert.Null(await service.GetAsync<OldShape>(key));
    }

    [Fact]
    public async Task TheUnreadableEntryIsEvicted_SoTheKeyRepairsItself()
    {
        // A miss alone would leave the bad bytes sitting there for the whole TTL, failing every reader that
        // does not also write. Evicting turns the key back into an ordinary cold key immediately.
        var key = Key("kpi:dashboard");
        var service = CreateService();

        await service.SetAsync(key, new OldShape("Ward A", 7), TimeSpan.FromMinutes(10));

        await service.GetAsync<NewShape>(key);

        Assert.False(_cache.Store.ContainsKey(key));
        Assert.Contains(key, _cache.Removed);
    }

    [Fact]
    public async Task AfterTheMiss_TheCallerWritesTheNewShapeAndTheNextReadIsAHit()
    {
        // The whole point of answering "miss": the caller then does what it does on any miss -- reads the
        // source and writes the entry back -- and the key is repaired as a side effect of being used.
        var key = Key("kpi:dashboard");
        var service = CreateService();

        await service.SetAsync(key, new OldShape("Ward A", 7), TimeSpan.FromMinutes(10));

        Assert.Null(await service.GetAsync<NewShape>(key));

        var fresh = new NewShape("Ward A", Guid.NewGuid());
        await service.SetAsync(key, fresh, TimeSpan.FromMinutes(10));

        Assert.Equal(fresh, await service.GetAsync<NewShape>(key));
    }

    [Fact]
    public async Task AValidEntryIsStillAHit_AndNothingIsLogged()
    {
        // The other half of every guard: it must not fire on the working case. A cache that logged a warning
        // on every hit would be switched off by the first person to read the logs.
        var key = Key("kpi:hit");
        var service = CreateService();
        var value = new OldShape("Ward A", 7);

        await service.SetAsync(key, value, TimeSpan.FromMinutes(10));

        Assert.Equal(value, await service.GetAsync<OldShape>(key));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AnAbsentKeyIsStillAMiss_WithNoLogAndNoEviction()
    {
        var key = Key("kpi:never-written");
        var service = CreateService();

        Assert.Null(await service.GetAsync<OldShape>(key));
        Assert.Empty(_logger.Entries);
        Assert.Empty(_cache.Removed);
    }

    [Fact]
    public async Task TheWarningNamesTheKeyAndTheTypeThatCouldNotReadIt()
    {
        // "Deserialization failed" sends somebody reading every cached DTO in the system. The key says which
        // entry, the type says which reader, and between them the fix is obvious.
        var key = Key("kpi:dashboard");
        var service = CreateService();

        await service.SetAsync(key, new OldShape("Ward A", 7), TimeSpan.FromMinutes(10));
        await service.GetAsync<NewShape>(key);

        var warning = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Warning);

        Assert.Contains(key, warning.Message);
        Assert.Contains(nameof(NewShape), warning.Message);
    }

    [Fact]
    public async Task TheSameBadKeyReadRepeatedly_IsLoggedOncePerKeyNotOncePerRequest()
    {
        // A deployment that changes a shared DTO invalidates every entry derived from it at once. Logging per
        // read would bury the one line that matters under thousands of copies of itself -- and the flood
        // arrives exactly when somebody is trying to read the logs to find out what broke.
        var key = Key("kpi:repeat");
        var service = CreateService();
        var json = JsonSerializer.SerializeToUtf8Bytes(new OldShape("Ward A", 7));

        for (var attempt = 0; attempt < 5; attempt++)
        {
            // Re-seeded each time, because the first read evicts it: this is the concurrent-readers case,
            // where several requests are already in flight against the same stale key.
            _cache.Store[key] = json;

            Assert.Null(await service.GetAsync<NewShape>(key));
        }

        Assert.Single(_logger.Entries);
    }

    [Fact]
    public async Task TwoDifferentBadKeys_AreLoggedSeparately()
    {
        // Per key, not once ever: the second key is a second thing to fix, and a process-wide latch would
        // hide it behind the first.
        var service = CreateService();
        var json = JsonSerializer.SerializeToUtf8Bytes(new OldShape("Ward A", 7));

        var first = Key("kpi:one");
        var second = Key("kpi:two");

        _cache.Store[first] = json;
        _cache.Store[second] = json;

        await service.GetAsync<NewShape>(first);
        await service.GetAsync<NewShape>(second);

        Assert.Equal(2, _logger.Entries.Count);
    }

    [Fact]
    public async Task AnEvictionThatFails_StillLeavesTheReadAsAMiss()
    {
        // The recovery path must not be able to fail the request it is recovering. If Redis refuses the
        // delete, the caller still gets a miss and still serves from the source -- reintroducing the throw
        // one line lower would have fixed nothing.
        var key = Key("kpi:dashboard");
        var service = CreateService();

        _cache.Store[key] = JsonSerializer.SerializeToUtf8Bytes(new OldShape("Ward A", 7));
        _cache.FailRemovals = true;

        Assert.Null(await service.GetAsync<NewShape>(key));

        // Both the unreadable entry and the failed eviction are reported.
        Assert.Equal(2, _logger.Entries.Count);
        Assert.Contains(_logger.Entries, e => e.Message.Contains("will expire on its TTL"));
    }

    // ---- Doubles -------------------------------------------------------------------------------------

    private sealed class FakeDistributedCache : IDistributedCache
    {
        public Dictionary<string, byte[]> Store { get; } = [];

        public List<string> Removed { get; } = [];

        public bool FailRemovals { get; set; }

        public byte[]? Get(string key) => Store.TryGetValue(key, out var bytes) ? bytes : null;

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));

        public void Refresh(string key) { }

        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

        public void Remove(string key)
        {
            if (FailRemovals)
                throw new InvalidOperationException("The cache refused the delete.");

            Removed.Add(key);
            Store.Remove(key);
        }

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            Remove(key);
            return Task.CompletedTask;
        }

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => Store[key] = value;

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
