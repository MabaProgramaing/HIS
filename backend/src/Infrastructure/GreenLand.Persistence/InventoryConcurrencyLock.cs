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
}
