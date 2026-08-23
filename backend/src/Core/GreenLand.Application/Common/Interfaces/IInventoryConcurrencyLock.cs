namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Serializes concurrent inventory postings against the same item/warehouse pair so that two
/// concurrent issues can never both read the same balance and overdraw stock. Must be called from
/// inside an open DB transaction -- the lock is released automatically when that transaction ends.
/// </summary>
public interface IInventoryConcurrencyLock
{
    Task AcquireAsync(Guid itemId, Guid warehouseId, CancellationToken cancellationToken = default);
}
