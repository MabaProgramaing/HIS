using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// Posts a ledger transaction against a real PostgreSQL fixture <b>the way production posts one</b>: inside
/// a transaction (HIS-181).
///
/// <para>
/// <b>Why this exists rather than eight copies of the same four lines.</b> Six Postgres-backed query-side
/// test classes each built a <see cref="PostInventoryTransactionCommandHandler"/> by hand and called
/// <c>Handle</c> directly, so nothing opened the transaction <c>TransactionBehavior</c> opens around every
/// command in production. The handler takes the inventory advisory lock, and a transaction-scoped advisory
/// lock outside a transaction is released inside its own statement — so <b>31 tests were exercising a lock
/// that protected nothing</b>, and were green. HIS-181's guard made that audible; this helper is what stops
/// it being re-introduced one convenience method at a time.
/// </para>
///
/// <para>
/// These are <em>seeding</em> calls in read-side tests: they are here to put rows in the ledger, not to test
/// the posting path (<c>InventoryCommandsThroughPipelineTests</c> does that). One transaction per post is
/// exactly what a caller gets in production, one command at a time.
/// </para>
/// </summary>
internal static class PostgresLedgerPosting
{
    public static Task<Result<Guid>> PostLedgerTransactionAsync(
        this PostgresFixture fixture, PostInventoryTransactionCommand command) =>
        fixture.UnitOfWork.ExecuteInTransactionAsync(
            ct => new PostInventoryTransactionCommandHandler(
                    fixture.UnitOfWork,
                    fixture.DbContext,
                    fixture.ConcurrencyLock,
                    new FakeCurrentUserService(),
                    new FakeDateTimeProvider())
                .Handle(command, ct),
            CancellationToken.None);
}
