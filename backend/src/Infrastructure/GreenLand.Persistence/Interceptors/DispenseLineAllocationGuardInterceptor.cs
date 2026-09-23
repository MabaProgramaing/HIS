using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GreenLand.Persistence.Interceptors;

/// <summary>
/// Refuses a dispense line that names a lot but does not say which lots it drew on (HIS-144).
///
/// <para>
/// <b>What it stops.</b> HIS-106 gave a dispense line <see cref="LotAllocation"/> rows, one per lot,
/// and kept <see cref="DispenseLine.StockLotId"/> populated with the <b>primary</b> lot so readers
/// written before allocations existed still saw a real lot. Its own log then warned that nothing
/// stopped a third path appearing: <i>"a DispenseLine created directly without AllocateLots vanishes
/// from both exposure reports."</i> It would also give a controlled drug a custody chain recorded
/// against one lot -- or, for a line created with a primary lot and no allocations at all, a chain
/// that names a lot the line never proved it took anything from.
/// </para>
///
/// <para>
/// <b>Why the rule is "names a lot" rather than "has allocations".</b> A line for an item that is not
/// lot-tracked legitimately has neither: <c>DispenseFeature</c> allocates only when the policy
/// actually chose a lot. Refusing every unallocated line would break that path, so the guard asks
/// the narrower and correct question -- <b>if this line says it came from a lot, it has to say which
/// lots.</b> That is exactly the shape the defect takes and nothing else.
/// </para>
///
/// <para>
/// <b>Ordering.</b> Registered beside <see cref="ChildInsertGuardInterceptor"/>, before the three
/// that write to the change tracker (audit, outbox, dispatch), for the reason HIS-049 and HIS-104
/// established: a guard must read the tracker as the handler left it, and a refused row must be
/// refused before anything stamps it, rotates a concurrency token on it, or stages an integration
/// message announcing a change that is not going to happen. Like the child-insert guard, this reads
/// the tracker and never writes to it, so it does not disturb that ordering.
/// </para>
/// </summary>
public sealed class DispenseLineAllocationGuardInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        Verify(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Verify(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void Verify(DbContext? context)
    {
        if (context is null)
            return;

        var inserted = context.ChangeTracker.Entries<DispenseLine>()
            .Where(entry => entry.State == EntityState.Added)
            .Select(entry => entry.Entity)
            .Where(line => line.StockLotId is not null)
            .Where(line => line.Allocations.Count == 0)
            .ToList();

        if (inserted.Count == 0)
            return;

        // The allocations may be tracked without having been handed to the parent's collection --
        // a path that adds them to their own set, which HIS-104 is precisely about encouraging.
        var allocatedLineIds = context.ChangeTracker.Entries<LotAllocation>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Unchanged or EntityState.Modified)
            .Select(entry => entry.Entity.DispenseLineId)
            .ToHashSet();

        var offenders = inserted.Where(line => !allocatedLineIds.Contains(line.Id)).ToList();

        if (offenders.Count == 0)
            return;

        throw new InvalidOperationException(
            "This save would write dispense line(s) "
            + string.Join(", ", offenders.Select(line => $"{line.Id} (lot {line.StockLotId})"))
            + " that name a stock lot but have no LotAllocation. A line that came from a lot has to "
            + "say which lots and how much from each: without that the controlled-drug register "
            + "records the custody chain against one lot, and the recall and cold-chain exposure "
            + "reports do not see the line at all. Call DispenseLine.AllocateLots(...) -- a single "
            + "lot is one share. See HIS-106 and HIS-144.");
    }
}
