using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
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
///
/// <para>
/// <b>How a database reaches a test (HIS-047).</b> The schema is built once per process into a
/// template; every test database is a <c>CREATE DATABASE ... TEMPLATE</c> clone of it. A clone is
/// not the "about one second" this file used to claim: 400-odd tables are a few thousand files, and
/// copying them takes 5-6 s on a Windows disk even when nothing else is running (measured: WAL_LOG
/// 5.3-5.6 s, FILE_COPY 6.8-8.7 s; ubuntu on the CI runner is well under a second). The cost is
/// not the bytes but the fsyncs: with <c>fsync = on</c> every one of those files is synced, either
/// inside the clone (FILE_COPY) or at the next checkpoint (WAL_LOG) -- and <c>DROP DATABASE</c>
/// forces a checkpoint, which the server log showed at 8-15 s idle and up to 385 s under load
/// when WAL_LOG clones had left tens of thousands of files pending. Cloning on the test's own thread behind one global
/// lock, with Npgsql's 30 s command timeout, is what produced the <c>CREATE DATABASE</c> timeouts
/// every long run reported: 190 tests queued behind each other while SQLite tests saturated the
/// same disk. So now:
/// </para>
/// <list type="bullet">
///   <item>Clones are made ahead of time by <see cref="WarmPool"/> on background threads, at most
///   two at once (a template copy is I/O-bound; two saturate a disk without stalling each other),
///   and a test takes a finished database instead of waiting on a cold clone. When the pool is
///   empty the test waits in-process for the next clone to finish -- a wait with no timeout, not
///   a command that can fail.</item>
///   <item>The admin connection's command timeout is 180 s, so a clone that is merely slow under
///   load is not reported as a failure.</item>
///   <item>Clones use <c>STRATEGY FILE_COPY</c>, so each pays its own fsyncs instead of leaving them
///   for the next checkpoint to stall everyone with. Drops use <c>WITH (FORCE)</c> and retry, one
///   at a time in the background, as soon as the test is done; the pool and the template are dropped when the
///   assembly's run finishes (<see cref="PostgresAwareTestFramework"/>); and a startup sweep removes only leftovers older than an hour (their names
///   carry a timestamp), so a second run on the same server cannot delete a running one's pool.</item>
/// </list>
/// </summary>
public sealed class PostgresFixture : IAsyncDisposable, IDisposable
{
    private const string DefaultServer =
        "Host=localhost;Port=5432;Username=postgres;Password=postgres;Include Error Detail=true";

    /// <summary>
    /// Every database this fixture creates is named <c>greenland_test[_template]_{yyyyMMddHHmmss}_{id}</c>.
    /// The timestamp is what lets the startup sweep tell "left behind by a killed run" from
    /// "belongs to a run that is going on right now" -- pg_database records no creation time.
    /// </summary>
    private static readonly Regex NamedWithStamp = new(
        @"^greenland_test_(?:template_)?(\d{14})_", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

    /// <summary>
    /// One database with the schema already in it, cloned per fixture instead of rebuilt.
    ///
    /// `EnsureCreated` against this model builds 400-odd tables and takes about fifteen seconds.
    /// Paying that per test made the approach too slow to extend beyond a handful of them.
    ///
    /// A process-wide Lazy: xunit runs one process per test assembly, so this is exactly one
    /// template per assembly however many test classes and collections use the fixture, and no
    /// <c>[Collection]</c> attribute is needed to share it (which would also serialise the classes).
    /// </summary>
    private static readonly Lazy<string> Template = new(CreateTemplateDatabase, isThreadSafe: true);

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

    /// <summary>
    /// The maintenance connection: database <c>postgres</c>, and enough command timeout that a
    /// clone which is slow because the disk is busy is waited for rather than declared failed.
    /// Npgsql's default of 30 s was the timeout every long run tripped on.
    /// </summary>
    private static string AdminConnectionString =>
        $"{ServerConnectionString};Database=postgres;Timeout=60;Command Timeout=180";

    public PostgresFixture()
    {
        _databaseName = WarmPool.Take();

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

    private static string Stamp() => DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    /// <summary>Builds the schema once per test run, and hands back the database holding it.</summary>
    private static string CreateTemplateDatabase()
    {
        var name = $"greenland_test_template_{Stamp()}_{Environment.ProcessId}";

        using (var admin = new NpgsqlConnection(AdminConnectionString))
        {
            admin.Open();

            SweepStaleDatabases(admin);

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
    /// Anything left by a run that was killed rather than finished. Without this they accumulate:
    /// a cancelled run leaves its warm pool, its template and one database per fixture that was
    /// live at the time, and nothing else ever removes them -- until the server has no room for
    /// the next clone.
    ///
    /// Only databases older than an hour, and only ones nothing is connected to. A second test run
    /// on the same server is a normal thing to do; its pooled databases are unconnected by design,
    /// and dropping them out from under it would fail its tests with "database does not exist".
    /// The age comes from the name; a name without a stamp predates HIS-047 and is dropped when
    /// unconnected, as before.
    /// </summary>
    private static void SweepStaleDatabases(NpgsqlConnection admin)
    {
        var stale = new List<string>();

        using (var list = new NpgsqlCommand(
            """
            SELECT d.datname FROM pg_database d
            WHERE d.datname LIKE 'greenland_test%'
              AND NOT EXISTS (SELECT 1 FROM pg_stat_activity a WHERE a.datname = d.datname)
            """, admin))
        using (var reader = list.ExecuteReader())
        {
            var cutoff = DateTime.UtcNow - StaleAfter;

            while (reader.Read())
            {
                var name = reader.GetString(0);

                if (NamedWithStamp.Match(name) is { Success: true } match)
                {
                    var created = DateTime.ParseExact(
                        match.Groups[1].Value, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

                    if (created > cutoff)
                    {
                        continue;
                    }
                }

                stale.Add(name);
            }
        }

        foreach (var database in stale)
        {
            // A concurrent run may have connected to it between the query and here, which is a
            // reason to skip it rather than to stop. No FORCE here for the same reason.
            try
            {
                using var dropStale = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database}\"", admin);
                dropStale.ExecuteNonQuery();
            }
            catch (PostgresException)
            {
                // In use elsewhere; leave it.
            }
        }
    }

    /// <summary>
    /// <c>DROP DATABASE ... WITH (FORCE)</c>, retried. A drop can lose a race with a connection the
    /// pool has not quite released, or queue behind a checkpoint on a busy disk; neither is worth
    /// failing a test that has already passed, and a database left behind is what the sweep is
    /// for if the retries run out too.
    /// </summary>
    private static void DropWithRetry(string database)
    {
        const int attempts = 3;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // A connection per attempt: a broken one is the likeliest reason to be retrying.
                using var admin = new NpgsqlConnection(AdminConnectionString);
                admin.Open();

                using var drop = new NpgsqlCommand(
                    $"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)", admin);

                drop.ExecuteNonQuery();
                return;
            }
            catch (Exception ex) when (attempt < attempts && ex is NpgsqlException or TimeoutException)
            {
                Thread.Sleep(TimeSpan.FromSeconds(2 * attempt));
            }
            catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
            {
                // Out of attempts: the sweep's problem, an hour from now.
                return;
            }
        }
    }

    /// <summary>
    /// This fixture's own connection string.
    ///
    /// The pool is capped deliberately. Npgsql pools per connection string, each fixture has its
    /// own database and therefore its own pool, and the server allows a hundred connections in
    /// total; test classes running in parallel could otherwise exhaust the server between them and
    /// fail with "sorry, too many clients already" -- a failure that would look like a bug in
    /// whichever test happened to draw the short straw.
    ///
    /// The command timeout is 180 s, not Npgsql's 30, for the same reason as on the maintenance
    /// connection: a checkpoint on this server syncs every file written since the last one -- a
    /// few thousand per cloned database -- and one was logged at 152 s while the disk was busy.
    /// A test's own INSERT queued behind it is slow, not wrong; run 3 of the HIS-047 measurements
    /// failed fifteen tests that way, and run 4 one more on the 15 s connection-open timeout.
    /// </summary>
    /// <summary>
    /// Counts the SQL one operation sends (HIS-129), the same counter the SQLite fixture carries, so
    /// a query-count bound can be written against whichever provider the query actually translates
    /// on. Dormant until a test calls <see cref="QueryCountInterceptor.Measure"/>.
    /// </summary>
    public QueryCountInterceptor QueryCounter { get; } = new();

    private string ConnectionString => $"{ServerConnectionString};Database={_databaseName};Maximum Pool Size=6;Timeout=60;Command Timeout=180";

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(ConnectionString)
            .AddInterceptors(
                QueryCounter,
                new ChildInsertGuardInterceptor(),
                new DispenseLineAllocationGuardInterceptor(),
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

        // Not dropped here: the test has passed and need not wait on the disk. WarmPool drops it in
        // the background, one at a time (why: at DropLater).
        WarmPool.DropLater(_databaseName);
    }

    /// <summary>
    /// Databases cloned before a test asks for one.
    ///
    /// Holds up to <see cref="Size"/> ready databases -- one per logical core, at most four, which is
    /// as many test classes as xunit runs at once on the machines this runs on -- and starts a
    /// replacement clone the moment one is taken, so the pool refills while the test that took it
    /// is still running. At most <see cref="CloneSlots"/> clones run concurrently: the copy is
    /// disk-bound, and a third would only make all three slower.
    ///
    /// A clone that fails (server gone, disk full) is handed to the next taker as its exception
    /// rather than swallowed: a pool that silently shrank would leave a test waiting forever.
    /// </summary>
    private static class WarmPool
    {
        public static readonly int Size = Math.Clamp(Environment.ProcessorCount, 1, 4);

        private static readonly SemaphoreSlim CloneSlots = new(2, 2);
        private static readonly BlockingCollection<(string? Name, Exception? Error)> Ready = new();
        private static readonly ConcurrentDictionary<string, byte> Unclaimed = new();
        private static readonly SemaphoreSlim DropSlot = new(1, 1);
        private static readonly ConcurrentDictionary<string, Task> PendingDrops = new();
        private static readonly Lazy<bool> Started = new(Start, isThreadSafe: true);

        /// <summary>
        /// Drops a used database in the background, one at a time; returns at once.
        ///
        /// Why one at a time and why right away, both from the server log of the HIS-047 runs.
        /// <c>DROP DATABASE</c> first forgets the dropped database's own pending fsyncs, then forces
        /// a checkpoint that syncs every <i>other</i> file written since the last checkpoint. Two
        /// drops in parallel measured 6.9 s against 1.1 s each. Batching twenty of them (run 4) was
        /// far worse: the first drop's checkpoint synced the nineteen others' files -- 60,000 fsyncs,
        /// 80 to 385 s, during which every test's INSERT and connection attempt stalled. Dropped as
        /// soon as its test is done, a database's files are forgotten before any checkpoint reaches
        /// them, and what the checkpoint syncs is whatever the pool cloned meanwhile. With
        /// <c>STRATEGY FILE_COPY</c> clones (see <see cref="Replenish"/>) that is nothing at all.
        /// </summary>
        public static void DropLater(string database)
        {
            PendingDrops[database] = Task.Run(() =>
            {
                DropSlot.Wait();

                try
                {
                    DropWithRetry(database);
                }
                finally
                {
                    DropSlot.Release();
                    PendingDrops.TryRemove(database, out _);
                }
            });
        }

        public static string Take()
        {
            _ = Started.Value;

            var (name, error) = Ready.Take();

            // Keep the pool at Size: the slot this test just emptied is refilled in the background.
            Replenish();

            if (error is not null)
            {
                throw new InvalidOperationException("PostgresFixture could not clone a test database from the template.", error);
            }

            Unclaimed.TryRemove(name!, out _);

            return name!;
        }

        private static bool Start()
        {
            // The template first, on this thread, so every clone below has something to copy and
            // its own failure (no server) surfaces where the first test can see it.
            _ = Template.Value;

            for (var i = 0; i < Size; i++)
            {
                Replenish();
            }

            return true;
        }

        private static void Replenish() => _ = Task.Run(() =>
        {
            CloneSlots.Wait();

            try
            {
                var name = $"greenland_test_{Stamp()}_{Guid.NewGuid():N}";

                using var admin = new NpgsqlConnection(AdminConnectionString);
                admin.Open();

                // FILE_COPY, not the WAL_LOG default. WAL_LOG pushes the template's pages through
                // shared buffers and leaves a few thousand files waiting for the next checkpoint to
                // fsync; on this fsync-bound Windows disk that made every later DROP DATABASE (an
                // immediate checkpoint) stall the whole server -- 13 checkpoints over 5 s in run 4,
                // 1,330 s between them, 780,000 files synced. FILE_COPY copies and syncs each file
                // inside this statement instead, so the clone pays for itself on this thread and
                // nobody else's checkpoint ever has to.
                using var create = new NpgsqlCommand(
                    $"CREATE DATABASE \"{name}\" TEMPLATE \"{Template.Value}\" STRATEGY FILE_COPY", admin);

                create.ExecuteNonQuery();

                Unclaimed[name] = 0;
                Ready.Add((name, null));
            }
            catch (Exception ex)
            {
                Ready.Add((null, ex));
            }
            finally
            {
                CloneSlots.Release();
            }
        });

        /// <summary>
        /// The used databases still queued, the ready ones nobody took, and the template. Called
        /// once, by <see cref="PostgresAwareTestFramework"/>, when the assembly's run is over and
        /// the runner is still waiting. Bounded, because a host on its way out should not hang on a
        /// slow server; whatever this misses is what the startup sweep is for, an hour later.
        /// </summary>
        public static void DropWhatTheRunLeft()
        {
            if (!Started.IsValueCreated)
            {
                return;
            }

            // First what tests already handed over: the drops still running or queued.
            try
            {
                Task.WhenAll(PendingDrops.Values.ToArray()).Wait(TimeSpan.FromMinutes(5));
            }
            catch (AggregateException)
            {
                // A drop that gave up has already been left to the sweep.
            }

            // Then the clones still in flight: the last tests' Take() each started a replacement,
            // and one that finishes after this list is made would be left for the sweep (run 7 of
            // the HIS-047 measurements left two that way). Holding both slots means none is running.
            var slotsHeld = 0;

            for (; slotsHeld < 2; slotsHeld++)
            {
                if (!CloneSlots.Wait(TimeSpan.FromMinutes(1)))
                    break;
            }

            var leftovers = Unclaimed.Keys.ToList();

            if (slotsHeld > 0)
                CloneSlots.Release(slotsHeld);

            if (Template.IsValueCreated)
            {
                leftovers.Add(Template.Value);
            }

            var budget = System.Diagnostics.Stopwatch.StartNew();

            foreach (var database in leftovers)
            {
                if (budget.Elapsed > TimeSpan.FromMinutes(2))
                {
                    break;
                }

                DropWithRetry(database);
            }
        }
    }

    /// <summary>End-of-run hook for <see cref="PostgresAwareTestFramework"/>; a no-op if no test used the fixture.</summary>
    public static void DropWhatTheRunLeft() => WarmPool.DropWhatTheRunLeft();
}

/// <summary>One independent database session: its own context, unit of work and lock.</summary>
public sealed record PostgresScope(
    ApplicationDbContext DbContext,
    UnitOfWork UnitOfWork,
    InventoryConcurrencyLock ConcurrencyLock,
    DocumentNumberGenerator DocumentNumberGenerator);
