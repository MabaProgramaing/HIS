namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Serializes concurrent inventory postings against the same item/warehouse pair so that two
/// concurrent issues can never both read the same balance and overdraw stock. Must be called from
/// inside an open DB transaction -- the lock is released automatically when that transaction ends.
/// </summary>
public interface IInventoryConcurrencyLock
{
    Task AcquireAsync(Guid itemId, Guid warehouseId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Serializes concurrent work against a <b>single record</b> rather than an item/warehouse pair
    /// (HIS-161).
    ///
    /// <para>
    /// <b>Why this is an addition and not a reinterpretation.</b> The pair overload guards stock
    /// balances, and it is correct for that. What it cannot guard is arithmetic over a counter that
    /// belongs to one row -- an outpatient prescription's remaining fills, say -- because two fills of
    /// the <em>same</em> prescription for the <em>same</em> drug take the same pair lock and two fills of
    /// <em>different</em> prescriptions for that drug are serialised for no reason. The key was the item,
    /// and the thing being counted was the prescription.
    /// </para>
    ///
    /// <para>
    /// <b>The two keys cannot collide.</b> PostgreSQL's advisory locks have two <b>separate</b> key
    /// spaces: the single-<c>bigint</c> form and the two-<c>int</c> form do not overlap. So a record lock
    /// taken here can never accidentally be the same lock as an item/warehouse lock, whatever the hashes
    /// happen to be.
    /// </para>
    ///
    /// <para>
    /// Like the overload above, this must be called from inside an open DB transaction; the lock is
    /// released when that transaction ends.
    /// </para>
    /// </summary>
    Task AcquireAsync(Guid recordId, CancellationToken cancellationToken = default);
}
