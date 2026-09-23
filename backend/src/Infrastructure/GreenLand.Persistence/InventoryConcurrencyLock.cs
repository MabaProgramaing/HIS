using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence;

/// <summary>
/// Postgres transaction-scoped advisory lock (pg_advisory_xact_lock) keyed on a hash of
/// (itemId, warehouseId). Auto-released on transaction commit or rollback -- never needs explicit
/// unlocking, which is what makes it safe to call from inside UnitOfWork.ExecuteInTransactionAsync.
/// </summary>
public sealed class InventoryConcurrencyLock(ApplicationDbContext dbContext) : IInventoryConcurrencyLock
{
    public Task AcquireAsync(Guid itemId, Guid warehouseId, CancellationToken cancellationToken = default)
    {
        var key1 = itemId.GetHashCode();
        var key2 = warehouseId.GetHashCode();

        return dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({key1}, {key2})", cancellationToken);
    }

    public Task AcquireAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        // The single-bigint advisory keyspace, which PostgreSQL keeps separate from the two-int one
        // used above -- so a record lock is never accidentally the same lock as an item/warehouse lock.
        //
        // The fold is written out rather than using GetHashCode() because this key has to mean the same
        // thing in every process that takes it: two API instances filling one prescription must contend.
        // Guid.GetHashCode() happens to be deterministic today, but nothing promises that, and a key
        // that silently stops matching is a lock that silently stops locking.
        var bytes = recordId.ToByteArray();
        var key = BitConverter.ToInt64(bytes, 0) ^ BitConverter.ToInt64(bytes, 8);

        return dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({key})", cancellationToken);
    }
}
