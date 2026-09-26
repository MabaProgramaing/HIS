using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence;

/// <summary>
/// Produces gapless, sequential document numbers of the form "{key}-{year}-{6-digit value}", e.g.
/// "PO-2026-000123". The atomic-increment mechanism is a single raw SQL
/// "UPDATE ... SET LastValue = LastValue + 1 WHERE ... RETURNING LastValue" statement executed via
/// EF Core's Database.SqlQuery -- NOT a naive read-then-write EF round trip. This matters because
/// read-then-write has a race window: two concurrent requests could both read LastValue=5, both
/// compute 6, and both hand out "...-000006". A single UPDATE...RETURNING is one atomic statement as
/// far as Postgres/SQLite's own row-level locking is concerned -- the database serializes concurrent
/// UPDATEs against the same row (via MVCC row locking in Postgres, and via SQLite's file-level write
/// lock), so the increment-and-read happens as one indivisible unit with no window for two callers to
/// observe the same LastValue. This is materially different from -- and simpler than -- an EF Core
/// optimistic-concurrency RowVersion + retry-on-DbUpdateConcurrencyException loop, which is also a
/// legitimate way to solve this but requires the retry loop to be implemented and would still need at
/// least 2 round trips per attempt.
///
/// First use of a (key, year) pair is handled with an INSERT ... ON CONFLICT DO NOTHING immediately
/// before the UPDATE, so no pre-seeding migration data is required -- the very first call for a new
/// key or a new calendar year lazily creates the row at LastValue=0 and then the UPDATE increments it
/// to 1, producing "...-000001". Year rollover falls out of the same mechanism: the WHERE clause is
/// keyed on the CURRENT year, so on January 1st there is no existing row for the new year, the
/// ON CONFLICT DO NOTHING insert creates a fresh LastValue=0 row for that year, and the update
/// increments only that new row -- the prior year's row and its LastValue are left untouched
/// (queryable forever as history), rather than being reset in place.
///
/// Honest limits: this is safe under real concurrent Postgres load because Postgres row locking
/// genuinely serializes the two statements below against the same primary key. It has NOT been
/// proven safe under genuine concurrent load in this codebase's test suite, because xUnit's SQLite
/// in-memory fixture runs tests sequentially within a process and a single SQLite connection --
/// spinning up parallel Task.WhenAll calls against one SQLite connection does not exercise the same
/// multi-connection contention Postgres would see in production. See DocumentNumberGeneratorTests for
/// what the concurrency test here actually does and does not demonstrate.
/// </summary>
public sealed class DocumentNumberGenerator(ApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IDocumentNumberGenerator
{
    public Task<string> GenerateAsync(string documentTypeKey, CancellationToken cancellationToken = default) =>
        GenerateAsync(documentTypeKey, facilityId: null, cancellationToken);

    public async Task<string> GenerateAsync(
        string documentTypeKey, Guid? facilityId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(documentTypeKey))
            throw new ArgumentException("Document type key is required.", nameof(documentTypeKey));

        var year = dateTimeProvider.UtcNow.Year;

        // A facility numbers its own documents only once someone has configured it to. Without a
        // policy the counter stays the shared one, so existing numbering is untouched.
        var policy = await ResolvePolicyAsync(documentTypeKey, facilityId, cancellationToken);
        var counterFacility = policy?.FacilityId ?? DocumentSequence.Shared;

        // Resolve the actual table identifier from EF's relational model rather than hardcoding it:
        // against Npgsql, DocumentSequenceConfiguration's ToTable("DocumentSequences", "shared") is a
        // real Postgres schema, and the table must be addressed as "shared"."DocumentSequences". SQLite
        // has no schema/ATTACH concept at all for a plain in-memory connection -- EF's Sqlite provider
        // silently drops the schema and creates a bare "DocumentSequences" table, so schema-qualifying
        // there produces "no such table". Only qualify with a schema when the provider is relational
        // and NOT Sqlite.
        var entityType = dbContext.Model.FindEntityType(typeof(DocumentSequence))!;
        var tableName = entityType.GetTableName()!;
        var schema = entityType.GetSchema();
        var isSqlite = dbContext.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? false;
        var qualifiedTable = schema is null || isSqlite ? $"\"{tableName}\"" : $"\"{schema}\".\"{tableName}\"";

        var insertSql =
            $"INSERT INTO {qualifiedTable} (\"DocumentTypeKey\", \"Year\", \"FacilityId\", \"LastValue\") " +
            "VALUES ({0}, {1}, {2}, 0) ON CONFLICT (\"DocumentTypeKey\", \"Year\", \"FacilityId\") DO NOTHING";

        await dbContext.Database.ExecuteSqlRawAsync(
            insertSql, [documentTypeKey, year, counterFacility], cancellationToken);

        var updateSql =
            $"UPDATE {qualifiedTable} SET \"LastValue\" = \"LastValue\" + 1 " +
            "WHERE \"DocumentTypeKey\" = {0} AND \"Year\" = {1} AND \"FacilityId\" = {2} " +
            "RETURNING \"LastValue\" AS \"Value\"";

        // Manually enumerate rather than call SqlQueryRaw<T>().SingleAsync(): an UPDATE ... RETURNING
        // statement is not composable SQL, so EF's SingleAsync (which wraps the query in an outer
        // SELECT to apply a row-limit) throws "non-composable SQL". Reading directly off the
        // async-enumerable executes the RETURNING statement as-is and takes the one row it produced,
        // with no further SQL generated around it.
        var values = new List<int>();

        await foreach (var value in dbContext.Database
                           .SqlQueryRaw<int>(updateSql, documentTypeKey, year, counterFacility)
                           .AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            values.Add(value);
        }

        var nextValue = values.Single();

        return policy is null
            ? $"{documentTypeKey}-{year}-{nextValue:D6}"
            : policy.Format(nextValue, year);
    }

    /// <summary>The facility's own policy if it has one, otherwise the fallback, otherwise none.</summary>
    private async Task<DocumentNumberPolicy?> ResolvePolicyAsync(
        string documentTypeKey, Guid? facilityId, CancellationToken cancellationToken)
    {
        var candidates = await dbContext.DocumentNumberPolicies.AsNoTracking()
            .Where(p => p.DocumentTypeKey == documentTypeKey
                        && p.IsActive
                        && (p.FacilityId == facilityId || p.FacilityId == null))
            .ToListAsync(cancellationToken);

        return candidates.FirstOrDefault(p => p.FacilityId == facilityId)
            ?? candidates.FirstOrDefault(p => p.FacilityId == null);
    }
}
