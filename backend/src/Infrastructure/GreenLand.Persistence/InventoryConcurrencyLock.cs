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
        EnsureInTransaction();

        var key1 = itemId.GetHashCode();
        var key2 = warehouseId.GetHashCode();

        return dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({key1}, {key2})", cancellationToken);
    }

    public Task AcquireAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        EnsureInTransaction();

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

    /// <summary>
    /// The precondition <see cref="IInventoryConcurrencyLock"/> has always stated, now enforced (HIS-181).
    ///
    /// <para>
    /// <b>The failure this replaces is the reason four lines are worth it.</b>
    /// <c>pg_advisory_xact_lock</c> called outside an explicit transaction runs in its own implicit one, so
    /// it <b>acquires and releases within the same statement</b>. The call returns successfully. The caller
    /// then walks its read-decide-write believing it is serialised, and <b>nothing anywhere reports a
    /// problem</b> — no exception, no log line, no failing test. The symptom is an occasional overdrawn
    /// balance under concurrency, which is the hardest class of bug to attribute back to its cause.
    /// </para>
    ///
    /// <para>
    /// <b>Nothing is wrong today and this is defence in depth.</b> Every call site is reached through a
    /// MediatR command, <c>TransactionBehavior</c> wraps every <c>IBaseCommand</c>, and the only
    /// <c>ISkipTransaction</c> implementors are the two auth commands, neither of which touches inventory.
    /// The risk is <b>non-local</b>: a future command that skips the transaction — an entirely reasonable
    /// thing to do for work that must survive a rollback — and that touches inventory anywhere in its
    /// handler silently loses the lock, and none of the call sites can see the property they depend on.
    /// </para>
    ///
    /// <para>
    /// The message states the <b>consequence</b>, not the rule. "Must be inside a transaction" sends the
    /// reader away to look up why; "released immediately and protects nothing" answers it in one line. Ported
    /// from <c>MyVilla.Infrastructure/Workflows/ResourceLock.cs</c>, which guards the same mechanism.
    /// </para>
    /// </summary>
    private void EnsureInTransaction()
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "An inventory concurrency lock must be taken inside a transaction; a transaction-scoped " +
                "advisory lock taken outside one is released the moment its own statement ends, so it " +
                "would protect nothing and the caller's read-decide-write would proceed unserialised.");
        }
    }
}
