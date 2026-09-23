using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GreenLand.Persistence;

/// <summary>
/// Physically moves every clinical record from one patient to another (spec §3).
///
/// The tables are discovered from the EF model rather than listed by hand: any mapped entity with a
/// Guid PatientId column is repointed, so a clinical domain added next month is merged correctly
/// without anyone remembering this file exists. Three deliberate exceptions:
/// the Patient row itself (the source survives, deactivated, pointing at the target),
/// PatientMergeRequest (the paperwork must keep saying which chart was absorbed), and
/// AuditEvent (append-only history of what actually happened at the time -- rewriting it would be
/// falsifying the trail).
///
/// Runs inside the caller's transaction; the per-table counts come back as the receipt.
/// </summary>
public sealed class PatientMergeExecutor(ApplicationDbContext dbContext) : IPatientMergeExecutor
{
    private static readonly Type[] Excluded = [typeof(Patient), typeof(PatientMergeRequest), typeof(AuditEvent)];

    public async Task<IReadOnlyDictionary<string, int>> MoveClinicalRecordsAsync(
        Guid sourcePatientId, Guid targetPatientId, CancellationToken cancellationToken)
    {
        var moved = new Dictionary<string, int>();

        foreach (var entityType in dbContext.Model.GetEntityTypes())
        {
            if (entityType.ClrType is null || Excluded.Contains(entityType.ClrType))
                continue;

            // Owned types (PersonName, ContactInfo, ...) share their owner's table and carry a
            // shadow "PatientId" FK that maps onto the owner's OWN key column -- updating that would
            // rewrite Patients.Id itself. Only real clinical aggregates are repointed.
            if (entityType.IsOwned())
                continue;

            var patientIdProperty = entityType.FindProperty("PatientId");

            if (patientIdProperty is null || patientIdProperty.ClrType != typeof(Guid) || patientIdProperty.IsPrimaryKey())
                continue;

            var tableName = entityType.GetTableName();
            var schema = entityType.GetSchema();

            if (tableName is null)
                continue;

            // The store-specific column name for THIS table: a property that exists on the CLR type
            // but is not mapped onto this table (owned splits, TPH bases) resolves to null and the
            // entity is skipped rather than guessed at.
            var storeObject = StoreObjectIdentifier.Table(tableName, schema);
            var columnName = patientIdProperty.GetColumnName(storeObject);

            if (columnName is null)
                continue;

            // SQLite (the test provider) has no schemas; everything lives under the bare table name.
            var supportsSchemas = !(dbContext.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? false);
            var qualifiedTable = schema is not null && supportsSchemas
                ? $"{Quote(schema)}.{Quote(tableName)}"
                : Quote(tableName);

            // EF1002 flags the interpolation, but the two patient ids travel as {0}/{1} placeholders and
            // reach the server as DbParameters; the only interpolated text is the table and column name,
            // read from the EF model above and never from a request. The identifiers cannot be
            // parameterised -- no provider accepts a parameter where a table name goes.
#pragma warning disable EF1002 // Risk of vulnerability to SQL injection.
            var count = await dbContext.Database.ExecuteSqlRawAsync(
                $"UPDATE {qualifiedTable} SET {Quote(columnName)} = {{0}} WHERE {Quote(columnName)} = {{1}}",
                [targetPatientId, sourcePatientId],
                cancellationToken);
#pragma warning restore EF1002

            if (count > 0)
                moved[entityType.ClrType.Name] = count;
        }

        return moved;
    }

    /// <summary>
    /// Double-quotes an identifier, doubling any embedded quote as SQL requires. Model identifiers are
    /// ours rather than a caller's, so this closes the escape rather than catching a live attack -- but
    /// it costs nothing and makes the string above safe to read at face value.
    /// </summary>
    private static string Quote(string identifier) => $"\"{identifier.Replace("\"", "\"\"")}\"";
}
