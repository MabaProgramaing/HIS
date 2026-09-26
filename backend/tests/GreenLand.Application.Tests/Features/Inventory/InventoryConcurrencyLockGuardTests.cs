using GreenLand.Application.Common.Models;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Persistence;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// The precondition <c>IInventoryConcurrencyLock</c> states is now enforced (HIS-181).
///
/// <para>
/// <b>There was no live defect, and that is stated first so nobody reads this as a bug fix.</b> All the
/// lock's call sites are reached through MediatR commands, <c>TransactionBehavior</c> wraps every
/// <c>IBaseCommand</c>, and the only two <c>ISkipTransaction</c> implementors are the auth commands, which
/// touch no inventory. What made the guard worth writing is the <b>shape of the failure</b> if that ever
/// stops being true: <c>pg_advisory_xact_lock</c> outside an explicit transaction acquires and releases
/// inside its own statement, so the call <em>succeeds</em> and the caller proceeds through its
/// read-decide-write unserialised with nothing reporting a problem. The symptom is an occasional overdrawn
/// stock balance under concurrency — the hardest kind of bug to trace back.
/// </para>
/// </summary>
public class InventoryConcurrencyLockGuardTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    /// <summary>
    /// SQLite is enough for this one and that is not a shortcut: the guard throws <b>before</b> any SQL is
    /// sent, so what is under test is reachable without a server. The inside-a-transaction case does need
    /// PostgreSQL, and has it below.
    /// </summary>
    [Fact]
    public async Task TakingTheLockOutsideATransaction_Throws_AndSaysWhatWouldGoWrong()
    {
        var lockService = new InventoryConcurrencyLock(_fixture.DbContext);

        var pairException = await Assert.ThrowsAsync<InvalidOperationException>(
            () => lockService.AcquireAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None));

        // Both overloads: the two advisory keyspaces are two code paths, and guarding one of them would
        // be exactly the half-measure this task is about.
        var recordException = await Assert.ThrowsAsync<InvalidOperationException>(
            () => lockService.AcquireAsync(Guid.NewGuid(), CancellationToken.None));

        // THE MESSAGE IS PART OF THE ASSERTION, deliberately. A guard whose message only says "must be
        // inside a transaction" gets deleted by the next person who trips it, because it reads like
        // ceremony; one that says what would otherwise go wrong survives, because it teaches the reason.
        foreach (var message in new[] { pairException.Message, recordException.Message })
        {
            Assert.Contains("protect nothing", message, StringComparison.Ordinal);
            Assert.Contains("released the moment", message, StringComparison.Ordinal);
            Assert.Contains("unserialised", message, StringComparison.Ordinal);
        }
    }

    public void Dispose() => _fixture.Dispose();
}

/// <summary>
/// The other half: inside a transaction the lock behaves exactly as it did. Needs a real server, because
/// <c>pg_advisory_xact_lock</c> is a PostgreSQL function that SQLite cannot execute at all — which is why
/// every SQLite-backed inventory test runs with <c>NoOpInventoryConcurrencyLock</c>.
/// </summary>
public class InventoryConcurrencyLockInsideATransactionTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();

    [RequiresPostgresFact]
    public async Task TakingTheLockInsideATransaction_StillSucceeds_SoTheGuardChangedNothingThatWorked()
    {
        var itemId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();

        // ExecuteInTransactionAsync is how every production call site arrives here -- either its own, or
        // TransactionBehavior's around the whole command.
        var result = await _fixture.UnitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                await _fixture.ConcurrencyLock.AcquireAsync(itemId, warehouseId, ct);
                await _fixture.ConcurrencyLock.AcquireAsync(itemId, ct);

                return Result.Success();
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
