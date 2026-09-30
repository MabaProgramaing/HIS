using GreenLand.Infrastructure.Repositories;
using GreenLand.Persistence;
using GreenLand.Persistence.Interceptors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// Real ApplicationDbContext + UnitOfWork against SQLite in-memory. Needed (rather than the EF
/// InMemory provider) because UnitOfWork.ExecuteInTransactionAsync opens a real DB transaction,
/// which the InMemory provider doesn't support but SQLite does -- this is what lets the ledger
/// handler tests exercise the actual transaction/locking code path.
/// </summary>
public sealed class SqliteInMemoryFixture : IDisposable
{
    private readonly SqliteConnection _connection;

    public ApplicationDbContext DbContext { get; }

    public UnitOfWork UnitOfWork { get; }

    public NoOpInventoryConcurrencyLock ConcurrencyLock { get; } = new();

    public MutableDateTimeProvider DocumentNumberClock { get; } = new(DateTimeOffset.UtcNow);

    public DocumentNumberGenerator DocumentNumberGenerator { get; }

    /// <summary>
    /// Counts the SQL one operation sends (HIS-129). Dormant until a test calls
    /// <see cref="QueryCountInterceptor.Measure"/>, so the other test files pay nothing for it.
    /// </summary>
    public QueryCountInterceptor QueryCounter { get; } = new();

    public SqliteInMemoryFixture()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            // The production roster, composed in one place (HIS-228). Before this the fixture listed four of
            // the five by hand and omitted the outbox interceptor, so the property the two outbox tests exist
            // to prove was not a property the rest of the suite exercised at all.
            .AddInterceptors([QueryCounter, .. InterceptorRoster.Production()])
            .Options;

        DbContext = new ApplicationDbContext(options);
        DbContext.Database.EnsureCreated();

        UnitOfWork = new UnitOfWork(DbContext);
        DocumentNumberGenerator = new DocumentNumberGenerator(DbContext, DocumentNumberClock);
    }

    public void Dispose()
    {
        DbContext.Dispose();
        _connection.Dispose();
    }
}
