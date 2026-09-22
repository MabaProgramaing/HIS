using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GreenLand.Persistence.Interceptors;

/// <summary>
/// Turns the child-insert defect into a loud failure at the save boundary (HIS-104). See
/// <see cref="ChildInsertGuard"/> for what the defect is and why the evidence is gathered at
/// tracking time rather than here.
///
/// <para>
/// Registered <em>first</em> of the four save interceptors, on purpose. The other three all write to
/// the change tracker: the audit interceptor stamps <c>ModifiedAt</c>/<c>ModifiedBy</c> and rotates
/// the concurrency token on every Modified entry, and the outbox interceptor adds rows for the
/// events on them. Running first means this sees the tracker exactly as the handler left it, and a
/// phantom row is refused before anything stamps it, rotates a token on it, or stages an integration
/// message announcing a change that is not going to happen. It reads the tracker and never writes to
/// it, so it does not disturb the ordering the other three depend on (HIS-049).
/// </para>
/// </summary>
public sealed class ChildInsertGuardInterceptor : SaveChangesInterceptor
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
        if (context is not ApplicationDbContext applicationDbContext)
            return;

        var offenders = applicationDbContext.ChildInsertGuard.Offenders(applicationDbContext);

        if (offenders.Count == 0)
            return;

        throw new InvalidOperationException(
            "This save would UPDATE "
            + string.Join(", ", offenders.Select(Describe))
            + " — rows nothing ever read. A child whose Id is assigned in the entity and handed to an "
            + "already-tracked parent is inferred Modified, not Added, so its insert becomes an UPDATE "
            + "of a row that was never written. Add it to its own set (dbContext.<Set>.Add(child)) to "
            + "state the intent; on a parent that is itself Added this is a no-op. "
            + "See docs/backend/Shared/ef-tracking.md (HIS-104).");
    }

    private static string Describe(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();

        var id = key is null
            ? "?"
            : string.Join("/", key.Properties.Select(p => entry.Property(p.Name).CurrentValue));

        return $"{entry.Metadata.ClrType.Name} {id}";
    }
}
