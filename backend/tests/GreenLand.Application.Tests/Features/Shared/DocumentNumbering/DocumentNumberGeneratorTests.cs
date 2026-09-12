using GreenLand.Domain.Entities.Shared;
using GreenLand.Application.Tests.TestDoubles;

namespace GreenLand.Application.Tests.Features.Shared.DocumentNumbering;

/// <summary>
/// Exercises DocumentNumberGenerator's atomic-increment mechanism against the same SQLite
/// in-memory fixture the rest of the suite uses. Note on the "concurrent" test at the bottom: it
/// proves the generator produces unique, gapless numbers when awaited concurrently through
/// Task.WhenAll against ONE SQLite connection in ONE process -- it does NOT prove the same safety
/// under genuine multi-connection Postgres contention, because SQLite's single-writer file lock and
/// this test's single shared connection serialize everything anyway, unlike independent Postgres
/// connections racing at the row-lock level. That gap is disclosed here and in doc.md rather than
/// treated as proof of production-grade concurrency safety.
/// </summary>
public sealed class DocumentNumberGeneratorTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task GenerateAsync_FirstCallForNewKey_ReturnsNumberOne()
    {
        var number = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");

        Assert.Equal($"PO-{_fixture.DocumentNumberClock.UtcNow.Year}-000001", number);
    }

    [Fact]
    public async Task GenerateAsync_SequentialCalls_IncrementWithoutGaps()
    {
        var first = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");
        var second = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");
        var third = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");

        var year = _fixture.DocumentNumberClock.UtcNow.Year;
        Assert.Equal($"PO-{year}-000001", first);
        Assert.Equal($"PO-{year}-000002", second);
        Assert.Equal($"PO-{year}-000003", third);
    }

    [Fact]
    public async Task GenerateAsync_DifferentDocumentTypeKeys_HaveIndependentCounters()
    {
        var po1 = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");
        var grn1 = await _fixture.DocumentNumberGenerator.GenerateAsync("GRN");
        var po2 = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");

        var year = _fixture.DocumentNumberClock.UtcNow.Year;
        Assert.Equal($"PO-{year}-000001", po1);
        Assert.Equal($"GRN-{year}-000001", grn1);
        Assert.Equal($"PO-{year}-000002", po2);
    }

    [Fact]
    public async Task GenerateAsync_YearRollover_ResetsToOneAndPreservesOldYearValue()
    {
        _fixture.DocumentNumberClock.UtcNow = new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);

        var lastOf2026 = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");
        var secondLastOf2026 = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");

        Assert.Equal("PO-2026-000001", lastOf2026);
        Assert.Equal("PO-2026-000002", secondLastOf2026);

        _fixture.DocumentNumberClock.UtcNow = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var firstOf2027 = await _fixture.DocumentNumberGenerator.GenerateAsync("PO");

        Assert.Equal("PO-2027-000001", firstOf2027);

        // The key gained a facility component; the unscoped counter is the all-zero sentinel.
        var sequence2026 = await _fixture.DbContext.DocumentSequences
            .FindAsync("PO", 2026, DocumentSequence.Shared);
        Assert.NotNull(sequence2026);
        Assert.Equal(2, sequence2026.LastValue);
    }

    [Fact]
    public async Task GenerateAsync_ConcurrentCallsForSameKey_ProduceUniqueNumbersWithNoDuplicates()
    {
        // Honesty note (see class doc comment): this proves uniqueness/gaplessness under
        // Task.WhenAll against one shared SQLite connection in one process -- a meaningfully weaker
        // guarantee than real concurrent Postgres connections, since SQLite serializes writes at the
        // connection/file level regardless of what this test does. Reported as-is, not as proof of
        // Postgres-equivalent concurrency safety.
        var tasks = Enumerable.Range(0, 20)
            .Select(_ => _fixture.DocumentNumberGenerator.GenerateAsync("CONCURRENT"))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Equal(20, results.Distinct().Count());

        var year = _fixture.DocumentNumberClock.UtcNow.Year;
        var expectedNumbers = Enumerable.Range(1, 20).Select(i => $"CONCURRENT-{year}-{i:D6}").ToHashSet();
        Assert.Equal(expectedNumbers, results.ToHashSet());
    }

    // ---- Facility-scoped numbering -------------------------------------------------------------
    //
    // Numbering used to be a single fixed format on a single counter, so two facilities interleaved
    // their purchase orders and neither could adopt the numbering its own finance department already
    // required. These cover the two halves of that: separate counters, and a configurable format.

    [Fact]
    public async Task GenerateAsync_TwoFacilities_CountIndependently()
    {
        var alpha = Guid.NewGuid();
        var beta = Guid.NewGuid();

        Policy("PO", "PO-A", alpha);
        Policy("PO", "PO-B", beta);

        var firstAtAlpha = await _fixture.DocumentNumberGenerator.GenerateAsync("PO", alpha);
        var firstAtBeta = await _fixture.DocumentNumberGenerator.GenerateAsync("PO", beta);
        var secondAtAlpha = await _fixture.DocumentNumberGenerator.GenerateAsync("PO", alpha);

        var year = _fixture.DocumentNumberClock.UtcNow.Year;

        // Beta starts at one rather than continuing Alpha's run.
        Assert.Equal($"PO-A-{year}-000001", firstAtAlpha);
        Assert.Equal($"PO-B-{year}-000001", firstAtBeta);
        Assert.Equal($"PO-A-{year}-000002", secondAtAlpha);
    }

    [Fact]
    public async Task GenerateAsync_WithNoPolicy_KeepsTheOriginalFormatAndSharedCounter()
    {
        var facility = Guid.NewGuid();

        // Configuring nothing must change nothing: this is what every existing caller does.
        var shared = await _fixture.DocumentNumberGenerator.GenerateAsync("GRN");
        var scoped = await _fixture.DocumentNumberGenerator.GenerateAsync("GRN", facility);

        var year = _fixture.DocumentNumberClock.UtcNow.Year;
        Assert.Equal($"GRN-{year}-000001", shared);
        Assert.Equal($"GRN-{year}-000002", scoped);
    }

    [Fact]
    public async Task GenerateAsync_PolicyWithoutYearAndCustomSeparator_IsHonoured()
    {
        var facility = Guid.NewGuid();
        Policy("ADJ", "ADJ", facility, includeYear: false, padding: 4, separator: "/");

        var number = await _fixture.DocumentNumberGenerator.GenerateAsync("ADJ", facility);

        Assert.Equal("ADJ/0001", number);
    }

    [Fact]
    public async Task GenerateAsync_FacilityPolicyBeatsTheFallback()
    {
        var facility = Guid.NewGuid();

        Policy("RFQ", "GROUP");
        Policy("RFQ", "SITE", facility);

        var number = await _fixture.DocumentNumberGenerator.GenerateAsync("RFQ", facility);

        Assert.StartsWith("SITE-", number);
    }

    [Fact]
    public async Task GenerateAsync_FallbackPolicyAppliesWhereAFacilityHasNoneOfItsOwn()
    {
        Policy("SRN", "GROUP");

        var number = await _fixture.DocumentNumberGenerator.GenerateAsync("SRN", Guid.NewGuid());

        Assert.StartsWith("GROUP-", number);
    }

    private void Policy(
        string key, string prefix, Guid? facilityId = null,
        bool includeYear = true, int padding = 6, string separator = "-")
    {
        _fixture.DbContext.DocumentNumberPolicies.Add(
            DocumentNumberPolicy.Create(key, prefix, facilityId, includeYear, padding, separator));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();
}
