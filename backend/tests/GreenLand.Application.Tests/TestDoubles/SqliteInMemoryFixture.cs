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

    public SqliteInMemoryFixture()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(
                new ChildInsertGuardInterceptor(),
                new AuditableEntitySaveChangesInterceptor(new FakeCurrentUserService(), new FakeDateTimeProvider()),
                new DispatchDomainEventsInterceptor(new NoOpPublisher()))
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
