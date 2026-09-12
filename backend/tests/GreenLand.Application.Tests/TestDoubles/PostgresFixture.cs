using GreenLand.Infrastructure.Repositories;
using GreenLand.Persistence;
using GreenLand.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// A real PostgreSQL database, for the handful of things SQLite cannot answer.
///
/// This deliberately does *not* replace <see cref="SqliteInMemoryFixture"/>, which 398 test files
/// use across every module. Postgres is slower and needs a server; making every test pay that to
/// benefit a dozen would be a bad trade. Use this only where the question is specifically about
/// behaviour SQLite gets wrong:
///
///   * <c>pg_advisory_xact_lock</c>, which SQLite cannot execute at all, so every inventory test
///     runs with <see cref="NoOpInventoryConcurrencyLock"/> and every "lock first, then read"
///     comment in the codebase is an unverified assertion.
///   * <c>DateTimeOffset</c> comparison in WHERE and ORDER BY, which SQLite cannot translate --
///     see <c>SqliteCannotTranslateDateTimeOffsetTests</c>. Twenty-two inventory handlers
///     materialise a whole table to work around it.
///
/// Each instance gets its own database, so tests cannot see each other's rows and can run in
/// parallel. Skips rather than fails when no server is reachable: see
/// <see cref="RequiresPostgresFactAttribute"/>.
/// </summary>
public sealed class PostgresFixture : IAsyncDisposable, IDisposable
{
    private const string DefaultServer =
        "Host=localhost;Port=5432;Username=postgres;Password=postgres;Include Error Detail=true";

    /// <summary>
    /// One database with the schema already in it, copied per fixture instead of rebuilt.
    ///
    /// `EnsureCreated` against this model builds 400-odd tables and takes about fifteen seconds.
    /// Paying that per test made the approach too slow to extend beyond a handful of them.
    /// `CREATE DATABASE ... TEMPLATE` is a file copy and takes about one, so the schema is built
    /// once per test run and cloned after that.
    ///
    /// Named per process so parallel test runs -- or a run that crashed and left one behind -- cannot
    /// collide.
    /// </summary>
    private static readonly Lazy<string> Template = new(CreateTemplateDatabase, isThreadSafe: true);

    /// <summary>
    /// Postgres refuses to copy a template that has any other session connected to it, and two
    /// simultaneous copies of the same template hit exactly that. Cloning is serialised for it.
    /// </summary>
    private static readonly object CloneGate = new();

    private readonly string _databaseName;
    private readonly List<ApplicationDbContext> _contexts = [];

    public ApplicationDbContext DbContext { get; }

    public UnitOfWork UnitOfWork { get; }

    /// <summary>The real thing, not the no-op: this is the whole point of the fixture.</summary>
    public InventoryConcurrencyLock ConcurrencyLock { get; }

    public MutableDateTimeProvider DocumentNumberClock { get; } = new(DateTimeOffset.UtcNow);

    public DocumentNumberGenerator DocumentNumberGenerator { get; }

    /// <summary>Where the server is. Override to point CI at its own instance.</summary>
    public static string ServerConnectionString =>
        Environment.GetEnvironmentVariable("GREENLAND_TEST_POSTGRES") ?? DefaultServer;

    public PostgresFixture()
    {
        _databaseName = $"greenland_test_{Guid.NewGuid():N}";

        var template = Template.Value;

        lock (CloneGate)
        {
            using var admin = new NpgsqlConnection($"{ServerConnectionString};Database=postgres");
            admin.Open();

            using var create = new NpgsqlCommand(
                $"CREATE DATABASE \"{_databaseName}\" TEMPLATE \"{template}\"", admin);

            create.ExecuteNonQuery();
        }

        DbContext = CreateContext();

        UnitOfWork = new UnitOfWork(DbContext);
        ConcurrencyLock = new InventoryConcurrencyLock(DbContext);
        DocumentNumberGenerator = new DocumentNumberGenerator(DbContext, DocumentNumberClock);
    }

    /// <summary>
    /// A second, independent connection to the same database.
    ///
    /// Two contexts sharing one connection cannot contend for a lock -- they would be the same
    /// session, and Postgres advisory locks are re-entrant within a session, so the test would pass
    /// while proving nothing. Concurrency tests need this.
    /// </summary>
    public PostgresScope CreateScope()
    {
        var context = CreateContext();
        var unitOfWork = new UnitOfWork(context);

        return new PostgresScope(
            context,
            unitOfWork,
            new InventoryConcurrencyLock(context),
            new DocumentNumberGenerator(context, DocumentNumberClock));
    }

    /// <summary>Builds the schema once per test run, and hands back the database holding it.</summary>
    private static string CreateTemplateDatabase()
    {
        var name = $"greenland_test_template_{Environment.ProcessId}";

        using (var admin = new NpgsqlConnection($"{ServerConnectionString};Database=postgres"))
        {
            admin.Open();

            // Anything left by a run that was killed rather than finished. Without this they
            // accumulate: a cancelled run leaves one database per fixture that was live at the
            // time, and nothing else ever removes them.
            // Only ones nothing is connected to, and dropped without FORCE. A second test run on the
            // same server is a normal thing to do, and FORCE would terminate its sessions out from
            // under it.
            using (var list = new NpgsqlCommand(
                """
                SELECT d.datname FROM pg_database d
                WHERE d.datname LIKE 'greenland_test%'
                  AND NOT EXISTS (SELECT 1 FROM pg_stat_activity a WHERE a.datname = d.datname)
                """, admin))
            using (var reader = list.ExecuteReader())
            {
                var stale = new List<string>();

                while (reader.Read())
                {
                    stale.Add(reader.GetString(0));
                }

                reader.Close();

                foreach (var database in stale)
                {
                    // A concurrent run may have connected to it between the query and here, which is
                    // a reason to skip it rather than to stop.
                    try
                    {
                        using var dropStale = new NpgsqlCommand(
                            $"DROP DATABASE IF EXISTS \"{database}\"", admin);

                        dropStale.ExecuteNonQuery();
                    }
                    catch (PostgresException)
                    {
                        // In use elsewhere; leave it.
                    }
                }
            }

            using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin);
            create.ExecuteNonQuery();
        }

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql($"{ServerConnectionString};Database={name}")
            .Options;

        using (var context = new ApplicationDbContext(options))
        {
            context.Database.EnsureCreated();
        }

        // Nothing may stay connected to a template, or every clone of it fails.
        NpgsqlConnection.ClearAllPools();

        return name;
    }

    /// <summary>
    /// This fixture's own connection string.
    ///
    /// The pool is capped deliberately. Npgsql pools per connection string, each fixture has its
    /// own database and therefore its own pool, and the server allows a hundred connections in
    /// total; test classes running in parallel could otherwise exhaust the server between them and
    /// fail with "sorry, too many clients already" -- a failure that would look like a bug in
    /// whichever test happened to draw the short straw.
    /// </summary>
    private string ConnectionString => $"{ServerConnectionString};Database={_databaseName};Maximum Pool Size=6";

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .AddInterceptors(
                new AuditableEntitySaveChangesInterceptor(new FakeCurrentUserService(), new FakeDateTimeProvider()),
                new DispatchDomainEventsInterceptor(new NoOpPublisher()))
            .Options;

        var context = new ApplicationDbContext(options);
        _contexts.Add(context);

        return context;
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public async ValueTask DisposeAsync()
    {
        foreach (var context in _contexts)
        {
            await context.DisposeAsync();
        }

        _contexts.Clear();

        // Only this fixture's pool: ClearAllPools would reach into every other fixture running in
        // parallel and drop connections they are between uses of.
        await using (var mine = new NpgsqlConnection(ConnectionString))
        {
            NpgsqlConnection.ClearPool(mine);
        }

        await using var admin = new NpgsqlConnection($"{ServerConnectionString};Database=postgres");
        await admin.OpenAsync();

        await using var drop = new NpgsqlCommand(
            $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)", admin);

        await drop.ExecuteNonQueryAsync();
    }
}

/// <summary>One independent database session: its own context, unit of work and lock.</summary>
public sealed record PostgresScope(
    ApplicationDbContext DbContext,
    UnitOfWork UnitOfWork,
    InventoryConcurrencyLock ConcurrencyLock,
    DocumentNumberGenerator DocumentNumberGenerator);
