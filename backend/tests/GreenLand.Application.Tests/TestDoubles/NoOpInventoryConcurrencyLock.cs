using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>SQLite has no advisory locks -- tests run single-threaded, so serialization isn't needed here.</summary>
public sealed class NoOpInventoryConcurrencyLock : IInventoryConcurrencyLock
{
    public Task AcquireAsync(Guid itemId, Guid warehouseId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task AcquireAsync(Guid recordId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
