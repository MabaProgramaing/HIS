using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Features.Inventory.Common;

/// <summary>
/// The one place that says in what order a batch of advisory locks is taken (HIS-162).
///
/// <para>
/// <b>Why order is the whole question.</b> A handler that locks one (item, warehouse) pair cannot
/// deadlock with itself. A handler that locks <em>several</em> in a loop can: two operations holding
/// each other's next lock wait forever. The fix is not more locking, it is <b>one deterministic
/// sequence</b> — if every caller asks for the same pairs in the same order, one of them simply waits
/// and then proceeds.
/// </para>
///
/// <para>
/// <b>Why this had to be extracted rather than copied a fourth time.</b>
/// <c>CreateWarehouseTransferCommandHandler</c> and <c>VoidWarehouseTransferCommandHandler</c> each
/// wrote the protocol out by hand — build a pair list, <c>.OrderBy(warehouse).ThenBy(item)</c>, then
/// acquire — and both were right. <c>CreateGoodsReceiptCommandHandler</c> walked
/// <c>request.Lines</c> <b>by index, in client-submitted order</b>, so two clients submitting the same
/// lines in different sequences could deadlock each other: not a load-dependent possibility but
/// <b>two users doing an ordinary thing in a different order</b>. A convention kept by remembering is a
/// convention that is already broken somewhere; this makes the ordering impossible to omit, because
/// there is nothing left to omit.
/// </para>
///
/// <para>
/// The sort is <b>warehouse then item</b>, matching the transfer handlers exactly. The direction does
/// not matter — only that every caller agrees — so the existing choice is kept rather than improved on.
/// </para>
/// </summary>
internal static class ConcurrencyLockOrdering
{
    /// <summary>
    /// Takes every lock the batch needs, up front and in the fixed order, before any ledger leg is
    /// posted.
    ///
    /// <para>
    /// Duplicates are collapsed: re-acquiring an advisory lock already held in this transaction is
    /// harmless but is a round trip for nothing, and a line list very often names one item twice.
    /// </para>
    ///
    /// <para>
    /// Like <see cref="IInventoryConcurrencyLock"/> itself, this must be called from inside an open
    /// transaction — the locks are released when it ends.
    /// </para>
    /// </summary>
    internal static async Task AcquireAllAsync(
        this IInventoryConcurrencyLock concurrencyLock,
        IEnumerable<(Guid ItemId, Guid WarehouseId)> pairs,
        CancellationToken cancellationToken = default)
    {
        var ordered = pairs
            .Distinct()
            .OrderBy(pair => pair.WarehouseId)
            .ThenBy(pair => pair.ItemId)
            .ToList();

        foreach (var pair in ordered)
            await concurrencyLock.AcquireAsync(pair.ItemId, pair.WarehouseId, cancellationToken);
    }
}
