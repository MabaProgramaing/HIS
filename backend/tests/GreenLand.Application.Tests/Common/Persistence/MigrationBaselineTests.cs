using System.Globalization;
using System.Text.RegularExpressions;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace GreenLand.Application.Tests.Common.Persistence;

/// <summary>
/// HIS-060: the migration history was squashed to one baseline because 188 Designer snapshots
/// (4.06 M lines) made <c>GreenLand.Persistence</c> need more than 3 GB to compile. These tests are
/// what keeps the squash honest:
///
/// <list type="bullet">
///   <item>the folder must stay small, or the same OOM comes back one migration at a time;</item>
///   <item>the three deploy artefacts (<c>deploy/legacy-migration-ids.txt</c>,
///   <c>deploy/migrate-legacy-idempotent.sql</c>, <c>deploy/adopt-baseline.sql</c>) must agree with
///   each other and with the migrations assembly, because the adoption script's constants are the
///   only bridge between an old database and the new history;</item>
///   <item>on a real Postgres, a database built from the baseline must have exactly the schema the
///   188 legacy migrations produce, and the adoption script must carry an existing database over
///   without touching one that is behind.</item>
/// </list>
/// See <c>docs/backend/Shared/migrations.md</c>.
/// </summary>
public class MigrationBaselineTests
{
    private const string BaselineId = "20260920173243_Baseline";
    private const string LastLegacyId = "20260914202859_AddUserUiPreferences";
    private const int LegacyMigrationCount = 188;

    /// <summary>
    /// Designer + snapshot for one migration is ~85 k lines; the baseline's Up() another ~32 k.
    /// 200 k leaves room for a normal year of migrations (each adds its own ~42 k Designer) before
    /// this trips — and when it trips, the answer is another squash, not a bigger number.
    /// </summary>
    private const int MaxMigrationsFolderLines = 200_000;

    private static readonly Regex MigrationId = new(@"^\d{14}_\w+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static string BackendRoot { get; } = FindBackendRoot();

    private static string MigrationsDirectory => Path.Combine(BackendRoot, "src", "Infrastructure", "GreenLand.Persistence", "Migrations");

    private static string DeployDirectory => Path.Combine(BackendRoot, "deploy");

    private static string LegacyScriptPath => Path.Combine(DeployDirectory, "migrate-legacy-idempotent.sql");

    private static string AdoptScriptPath => Path.Combine(DeployDirectory, "adopt-baseline.sql");

    private static string LegacyIdsPath => Path.Combine(DeployDirectory, "legacy-migration-ids.txt");

    [Fact]
    public void MigrationsFolder_StaysUnderTheLineBudget()
    {
        var files = Directory.GetFiles(MigrationsDirectory, "*.cs");
        var lines = files.Sum(f => File.ReadLines(f).Count());

        Assert.True(
            lines < MaxMigrationsFolderLines,
            $"src/Infrastructure/GreenLand.Persistence/Migrations holds {lines:N0} lines across {files.Length} files; "
            + $"the budget is {MaxMigrationsFolderLines:N0}. Every migration's Designer file is a full copy of the model, "
            + "and 188 of them put csc past 3 GB (HIS-060). Squash the history to a new baseline — see docs/backend/Shared/migrations.md.");
    }

    [Fact]
    public void MigrationsAssembly_StartsAtTheBaseline_AndContainsNoLegacyId()
    {
        var migrations = MigrationsInAssembly();
        var legacy = LegacyIds();

        Assert.NotEmpty(migrations);
        Assert.Equal(BaselineId, migrations[0]);
        Assert.Empty(migrations.Intersect(legacy, StringComparer.Ordinal));
        Assert.All(migrations, id => Assert.Matches(MigrationId, id));
    }

    [Fact]
    public void LegacyIdList_IsTheOrderedHistory_EndingWhereTheAdoptScriptExpects()
    {
        var legacy = LegacyIds();

        Assert.Equal(LegacyMigrationCount, legacy.Count);
        Assert.Equal(LastLegacyId, legacy[^1]);
        Assert.Equal(legacy, legacy.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(legacy.Count, legacy.Distinct(StringComparer.Ordinal).Count());
        Assert.All(legacy, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(legacy[^1], BaselineId) < 0, "every legacy id must sort before the baseline: adopt-baseline.sql deletes by that ordering");
    }

    [Fact]
    public void LegacyScript_InsertsEveryLegacyId_AndNotTheBaseline()
    {
        var script = File.ReadAllText(LegacyScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => (Id: m.Groups[1].Value, Version: m.Groups[2].Value))
            .ToList();

        Assert.Equal(LegacyIds(), inserted.Select(i => i.Id).ToList());
        Assert.DoesNotContain(BaselineId, script);
        Assert.Equal(LegacyMigrationCount, LegacyScriptSegments().Count);

        // After its header comment the script must open with the history table so a brand-new
        // database can take it too.
        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r')).First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));
        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void AdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptScriptPath);

        Assert.Contains($"last_legacy  constant text := '{LastLegacyId}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{BaselineId}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    [RequiresPostgresFact]
    public async Task FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce()
    {
        await using var fromBaseline = await TestDatabase.CreateAsync();
        await using var fromLegacy = await TestDatabase.CreateAsync();

        await using (var context = fromBaseline.CreateContext())
        {
            await context.Database.MigrateAsync();

            Assert.Empty(await context.Database.GetPendingMigrationsAsync());
            Assert.Equal(new[] { BaselineId }, await context.Database.GetAppliedMigrationsAsync());
        }

        await fromLegacy.ExecuteAsync(LegacyScriptSegments());

        Assert.Equal(LegacyIds(), await fromLegacy.HistoryAsync());

        var expected = await fromLegacy.SchemaAsync();
        var actual = await fromBaseline.SchemaAsync();

        // A legacy `AddColumn(nullable: false, defaultValue: x)` leaves a DEFAULT on the column so the
        // rows that already existed could be backfilled; the model never had a default, so the
        // baseline's CREATE TABLE has none. The application always writes those columns explicitly,
        // so only a constant literal may be missing that way — a function default (now(), gen_random_uuid())
        // would be a real model difference and still fails.
        var missing = expected.Except(actual, StringComparer.Ordinal)
            .Where(row => !(row.StartsWith("default:", StringComparison.Ordinal) && BackfillDefault.IsMatch(row)))
            .ToList();
        var extra = actual.Except(expected, StringComparer.Ordinal).ToList();

        Assert.True(
            missing.Count == 0 && extra.Count == 0,
            "The baseline does not reproduce the legacy schema."
            + $"{Environment.NewLine}Only in legacy ({missing.Count}):{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", missing.Take(40))}"
            + $"{Environment.NewLine}Only in baseline ({extra.Count}):{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", extra.Take(40))}");

        Assert.True(expected.Count > 1000, $"schema dump looks empty ({expected.Count} rows) — the comparison proves nothing");
    }

    [RequiresPostgresFact]
    public async Task AdoptScript_OnADatabaseAtTheLastLegacyMigration_LeavesOneHistoryRow_AndNothingPending()
    {
        await using var database = await TestDatabase.CreateAsync();

        await database.ExecuteAsync(LegacyScriptSegments());
        Assert.Equal(LegacyMigrationCount, (await database.HistoryAsync()).Count);

        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());

        // Idempotent: a second run is a no-op.
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());

        await using var context = database.CreateContext();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());

        // The application's boot-time Migrate() must now be a no-op, not a second CREATE TABLE.
        await context.Database.MigrateAsync();
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());
    }

    [RequiresPostgresFact]
    public async Task AdoptScript_OnADatabaseTwoMigrationsBehind_DoesNothing_UntilTheLegacyScriptCatchesItUp()
    {
        await using var database = await TestDatabase.CreateAsync();
        var segments = LegacyScriptSegments();

        await database.ExecuteAsync(segments.Take(LegacyMigrationCount - 2));
        var behind = await database.HistoryAsync();
        Assert.Equal(LegacyMigrationCount - 2, behind.Count);
        Assert.DoesNotContain(LastLegacyId, behind);

        // Two behind: the script must refuse to fake a complete history.
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        Assert.Equal(behind, await database.HistoryAsync());

        // The deploy order: legacy script (catches up the last two) -> adopt -> EF sees only the baseline.
        await database.ExecuteAsync(segments);
        Assert.Equal(LegacyMigrationCount, (await database.HistoryAsync()).Count);

        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());

        await using var context = database.CreateContext();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
    }

    [RequiresPostgresFact]
    public async Task AdoptScript_OnAnEmptyDatabase_DoesNothing_AndTheBaselineAppliesNormally()
    {
        await using var database = await TestDatabase.CreateAsync();

        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        Assert.Null(await database.HistoryOrNullAsync());

        await using var context = database.CreateContext();
        await context.Database.MigrateAsync();

        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());
    }

    private static IReadOnlyList<string> MigrationsInAssembly()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused")
            .Options;

        using var context = new ApplicationDbContext(options);

        return context.Database.GetMigrations().ToList();
    }

    private static List<string> LegacyIds() =>
        File.ReadAllLines(LegacyIdsPath)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

    /// <summary>
    /// The idempotent script as EF emits it for Npgsql: the history table, then one
    /// <c>START TRANSACTION … COMMIT;</c> block per migration. Splitting at the commits gives one
    /// segment per legacy migration, which is what "a database N migrations behind" is made of.
    /// </summary>
    private static List<string> LegacyScriptSegments()
    {
        var script = File.ReadAllText(LegacyScriptPath);
        var segments = Regex.Split(script, @"(?<=COMMIT;)\r?\n")
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();

        Assert.All(segments, s => Assert.EndsWith("COMMIT;", s, StringComparison.Ordinal));

        return segments;
    }

    private static readonly Regex BackfillDefault = new(
        @"^default:[^:]+:(?:true|false|-?\d+(?:\.\d+)?|'[^']*'::[a-z ]+)$",
        RegexOptions.CultureInvariant);

    private static string FindBackendRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "GreenLand.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("GreenLand.slnx not found above " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// A brand-new, empty database — not a clone of <see cref="PostgresFixture"/>'s template, whose
    /// schema comes from <c>EnsureCreated</c> and would prove nothing about migrations. Named with
    /// the fixture's stamp so its stale-sweep can remove one a killed run leaves behind.
    /// </summary>
    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string _name;

        private TestDatabase(string name) => _name = name;

        private static string AdminConnectionString => $"{PostgresFixture.ServerConnectionString};Database=postgres;Command Timeout=180";

        private string ConnectionString => $"{PostgresFixture.ServerConnectionString};Database={_name};Command Timeout=600;Maximum Pool Size=4";

        public static async Task<TestDatabase> CreateAsync()
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var name = $"greenland_test_{stamp}_baseline_{Guid.NewGuid():N}";

            await using var admin = new NpgsqlConnection(AdminConnectionString);
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin);
            await create.ExecuteNonQueryAsync();

            return new TestDatabase(name);
        }

        public ApplicationDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(ConnectionString).Options);

        public Task ExecuteAsync(string sql) => ExecuteAsync([sql]);

        /// <summary>
        /// Runs each script one statement at a time. Npgsql splits a multi-statement command at
        /// every top-level semicolon but does not know EF's <c>$EF$ … $EF$</c> dollar-quoted DO
        /// blocks, so it would cut them in the middle; <see cref="Statements"/> knows.
        /// </summary>
        public async Task ExecuteAsync(IEnumerable<string> scripts)
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();

            foreach (var script in scripts)
            {
                foreach (var sql in Statements(script))
                {
                    await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 600 };
                    await command.ExecuteNonQueryAsync();
                }
            }
        }

        /// <summary>
        /// Splits at top-level semicolons only: not inside <c>'…'</c>, <c>"…"</c>, <c>$tag$…$tag$</c>
        /// or a <c>--</c> comment. Exactly what psql does with the same file.
        /// </summary>
        private static IEnumerable<string> Statements(string script)
        {
            var start = 0;

            for (var i = 0; i < script.Length; i++)
            {
                switch (script[i])
                {
                    case '\'':
                    case '"':
                        i = script.IndexOf(script[i], i + 1);
                        if (i < 0) throw new FormatException("unterminated quote in migration script");
                        break;

                    case '-' when i + 1 < script.Length && script[i + 1] == '-':
                        i = script.IndexOf('\n', i);
                        if (i < 0) i = script.Length;
                        break;

                    case '$':
                        var close = script.IndexOf('$', i + 1);
                        if (close < 0) break;
                        var tag = script[i..(close + 1)];
                        if (!Regex.IsMatch(tag, @"^\$\w*\$$")) break;
                        i = script.IndexOf(tag, close + 1, StringComparison.Ordinal);
                        if (i < 0) throw new FormatException($"unterminated dollar quote {tag} in migration script");
                        i += tag.Length - 1;
                        break;

                    case ';':
                        var statement = script[start..i].Trim();
                        if (statement.Length > 0) yield return statement;
                        start = i + 1;
                        break;
                }
            }

            var tail = script[start..].Trim();
            if (tail.Length > 0) yield return tail;
        }

        public async Task<List<string>> HistoryAsync() =>
            await HistoryOrNullAsync() ?? throw new InvalidOperationException("__EFMigrationsHistory does not exist");

        public async Task<List<string>?> HistoryOrNullAsync()
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();

            await using (var exists = new NpgsqlCommand("SELECT to_regclass('\"__EFMigrationsHistory\"') IS NOT NULL", connection))
            {
                if (await exists.ExecuteScalarAsync() is not true)
                {
                    return null;
                }
            }

            var rows = new List<string>();
            await using var list = new NpgsqlCommand("SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"", connection);
            await using var reader = await list.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                rows.Add(reader.GetString(0));
            }

            return rows;
        }

        /// <summary>
        /// Everything that defines the schema, one line per fact, order-independent: schemas,
        /// tables, columns (type, nullability, default, length/precision/scale — not ordinal
        /// position, which legitimately differs between "created whole" and "added over time"),
        /// constraints by definition, indexes by definition, sequences.
        /// </summary>
        public async Task<HashSet<string>> SchemaAsync()
        {
            const string sql = """
                SELECT 'schema:' || schema_name
                FROM information_schema.schemata
                WHERE schema_name NOT IN ('pg_catalog', 'information_schema', 'pg_toast')
                UNION ALL
                SELECT 'table:' || table_schema || '.' || table_name || ':' || table_type
                FROM information_schema.tables
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'column:' || table_schema || '.' || table_name || '.' || column_name
                       || ':' || data_type || ':' || udt_name || ':' || is_nullable
                       || ':' || coalesce(character_maximum_length::text, '')
                       || ':' || coalesce(numeric_precision::text, '') || ':' || coalesce(numeric_scale::text, '')
                       || ':' || coalesce(datetime_precision::text, '')
                       || ':' || is_identity || ':' || coalesce(identity_generation, '')
                FROM information_schema.columns
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'default:' || table_schema || '.' || table_name || '.' || column_name || ':' || column_default
                FROM information_schema.columns
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema') AND column_default IS NOT NULL
                UNION ALL
                SELECT 'constraint:' || n.nspname || '.' || c.relname || '.' || con.conname
                       || ':' || con.contype::text || ':' || pg_get_constraintdef(con.oid)
                FROM pg_constraint con
                JOIN pg_class c ON c.oid = con.conrelid
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname NOT IN ('pg_catalog', 'information_schema') AND con.contype <> 'n'
                UNION ALL
                SELECT 'index:' || schemaname || '.' || tablename || '.' || indexname || ':' || indexdef
                FROM pg_indexes
                WHERE schemaname NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'sequence:' || sequence_schema || '.' || sequence_name || ':' || data_type
                       || ':' || start_value || ':' || increment || ':' || minimum_value || ':' || maximum_value
                FROM information_schema.sequences
                """;

            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 180 };
            await using var reader = await command.ExecuteReaderAsync();

            var rows = new HashSet<string>(StringComparer.Ordinal);

            while (await reader.ReadAsync())
            {
                rows.Add(reader.GetString(0));
            }

            return rows;
        }

        public async ValueTask DisposeAsync()
        {
            await using (var mine = new NpgsqlConnection(ConnectionString))
            {
                NpgsqlConnection.ClearPool(mine);
            }

            try
            {
                await using var admin = new NpgsqlConnection(AdminConnectionString);
                await admin.OpenAsync();
                await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)", admin);
                await drop.ExecuteNonQueryAsync();
            }
            catch (NpgsqlException)
            {
                // Left for PostgresFixture's stale sweep (the name carries the stamp it looks for).
            }
        }
    }
}
