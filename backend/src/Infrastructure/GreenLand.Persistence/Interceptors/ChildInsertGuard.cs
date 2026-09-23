using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GreenLand.Persistence.Interceptors;

/// <summary>
/// Watches one <see cref="DbContext"/> for the child-insert defect (HIS-104).
///
/// The defect: every entity in this domain assigns its own <c>Id</c> in a factory method, so when a
/// new child is handed to a parent the change tracker has already loaded, EF sees a set primary key
/// and takes the row for one that exists. The insert goes out as an UPDATE of a row that was never
/// written: either zero rows affected and a <c>DbUpdateConcurrencyException</c> blaming concurrency
/// for something that is not a collision, or, when the id happens to belong to an existing row, a
/// quiet overwrite of somebody else's record. HIS-079 found the first instance the hard way: every
/// kit refill was broken.
///
/// The evidence this guard needs is "was this entity ever read from the database", and that is gone
/// by the time any save interceptor runs: a <see cref="EntityState.Modified"/> entry looks the same
/// whether it was loaded and edited or conjured out of a navigation. So the evidence is collected at
/// the moment of tracking, through <see cref="ChangeTracker.Tracked"/>, which reports whether the
/// entity came from a query.
///
/// Two states count as "EF decided this row already exists": <see cref="EntityState.Unchanged"/> and
/// <see cref="EntityState.Modified"/>. Both halves are load-bearing, because which one EF picks
/// depends on how the child was reached -- replacing a collection the parent never loaded tracks it
/// straight to Modified, while adding to a collection the parent did load tracks it Unchanged and
/// change detection flips it a moment later. <see cref="EntityState.Added"/> and
/// <see cref="EntityState.Deleted"/> are never inferred: somebody called Add or Remove and said what
/// they meant.
///
/// <para>
/// <b>What is not the defect, and how this tells the difference.</b> An aggregate read through a
/// specification comes back detached (<c>BaseSpecification.AsNoTracking</c> is true by default), so
/// <c>GenericRepository.Update</c> attaches it and everything hanging off it -- root and existing
/// children alike -- as Modified, none of it read by this context. Taking that for the defect would
/// condemn every ordinary update in the codebase. The distinguishing fact is the <em>parent</em>:
/// the defect is a child handed to a parent <em>this context loaded</em>. So an entry is only
/// refused when it is the dependent end of a collection navigation whose principal is tracked
/// <b>and came from a query</b>. Under an attached root nothing is, so the whole graph is taken at
/// the developer's word.
/// </para>
///
/// That leaves one case deliberately uncovered: a genuinely new child added to a detached root and
/// saved through <c>Update</c>. EF marks it Modified exactly as it marks the root's existing
/// children, and nothing here can tell them apart. Those call sites -- Billing's bank reconciliation
/// and budget handlers -- already add the child to its own set by hand, with a comment saying why.
///
/// Owned types are excluded throughout. They share their owner's key and are written with the owner
/// by definition, so a Modified owned entry is never an insert pretending to be an update.
/// </summary>
public sealed class ChildInsertGuard
{
    private readonly HashSet<object> _suspects = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<object> _queried = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<object> _named = new(ReferenceEqualityComparer.Instance);

    public void Watch(DbContext context)
    {
        context.ChangeTracker.Tracked += OnTracked;

        // Only a save that went through clears the slate. A save that failed -- refused by this
        // guard, or rejected by the database for any other reason -- leaves the same entries tracked
        // and in the same state, and change detection will not announce them a second time.
        // Forgetting them there would let a retry push the phantom row straight through.
        context.SavedChanges += (_, _) => Reset();
    }

    /// <summary>
    /// "I mean this row." Called by <c>GenericRepository.Update</c> immediately before it attaches a
    /// detached aggregate root, so the root itself is never a candidate. It covers the one object
    /// named, never the graph hanging off it.
    /// </summary>
    public void Allow(object entity) => _named.Add(entity);

    private void Reset()
    {
        _suspects.Clear();
        _queried.Clear();
        _named.Clear();
    }

    private void OnTracked(object? sender, EntityTrackedEventArgs e)
    {
        if (e.Entry.Metadata.IsOwned())
            return;

        if (e.FromQuery)
        {
            _queried.Add(e.Entry.Entity);
            return;
        }

        if (e.Entry.State is (EntityState.Unchanged or EntityState.Modified) && !_named.Contains(e.Entry.Entity))
            _suspects.Add(e.Entry.Entity);
    }

    /// <summary>
    /// The entries that are about to be UPDATEd although nothing ever read them.
    ///
    /// Reading <see cref="ChangeTracker.Entries()"/> is what runs change detection, and change
    /// detection is what tracks the child in the first place -- so the entries have to be taken
    /// before asking whether there is anything to look at. Checking the suspect set first finds it
    /// empty every time, which is exactly the hole this comment exists to stop being reopened.
    /// </summary>
    public IReadOnlyList<EntityEntry> Offenders(DbContext context)
    {
        var entries = context.ChangeTracker.Entries().ToList();

        if (_suspects.Count == 0)
            return [];

        return entries
            .Where(entry => entry.State == EntityState.Modified
                            && _suspects.Contains(entry.Entity)
                            && HasQueriedParent(entry, entries))
            .ToList();
    }

    /// <summary>
    /// True when this entry is the child end of a collection navigation whose parent this context
    /// read. That is the defect's own definition -- "added to an already-tracked parent" -- and the
    /// line between it and an ordinary detached update.
    /// </summary>
    private bool HasQueriedParent(EntityEntry entry, List<EntityEntry> entries)
    {
        foreach (var foreignKey in entry.Metadata.GetForeignKeys())
        {
            // Only a parent that holds a collection of these. A plain reference -- an order pointing
            // at its supplier -- is not the parent/child relationship that matters here.
            if (foreignKey.PrincipalToDependent?.IsCollection != true)
                continue;

            if (!TryReadKey(entry, foreignKey.Properties, out var values))
                continue;

            foreach (var candidate in entries)
            {
                if (!_queried.Contains(candidate.Entity))
                    continue;

                if (!foreignKey.PrincipalEntityType.ClrType.IsInstanceOfType(candidate.Entity))
                    continue;

                if (TryReadKey(candidate, foreignKey.PrincipalKey.Properties, out var parentValues)
                    && values.SequenceEqual(parentValues))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryReadKey(EntityEntry entry, IReadOnlyList<IProperty> properties, out object?[] values)
    {
        values = new object?[properties.Count];

        for (var i = 0; i < properties.Count; i++)
        {
            var value = entry.Property(properties[i].Name).CurrentValue;

            if (value is null)
                return false;

            values[i] = value;
        }

        return true;
    }
}
