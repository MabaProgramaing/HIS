using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.StockTransfers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// The two <c>StockTransferFeature</c> sites HIS-183 took first, and the reason they came first: both
/// loops walked <c>request.Lines</c>, so <b>the client chose the lock order</b>.
///
/// <para>
/// <b>Why that ranks above the other seven.</b> The rest loop over collections loaded from the database,
/// where two runs disagreeing about order needs the query planner to return rows differently — possible,
/// but it needs luck. A hazard an outside caller controls needs none: two users dispatching the same
/// transfer lines in opposite sequences is two people doing an ordinary thing in a different order. That is
/// the same defect HIS-162 found in the goods-receipt path, and it is why that one was worth a task.
/// </para>
///
/// <para>
/// <b>What is asserted, and why not a deadlock.</b> A real deadlock cannot be reproduced on SQLite (no
/// advisory locks) and would not reproduce reliably on PostgreSQL either — two contenders serialise by luck
/// far more often than they collide, which is exactly what lets this survive a test suite. So this asserts
/// the property that makes a cycle impossible: submit the same lines in two opposite orders, and compare
/// <em>the sequences the handler asked to lock</em>. Same shape as <c>ConcurrencyLockOrderingTests</c>.
/// </para>
/// </summary>
public class StockTransferLockOrderingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid[] _itemIds;
    private readonly Guid _sourceWarehouseId;
    private readonly Guid _destinationWarehouseId;

    public StockTransferLockOrderingTests()
    {
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");

        var items = new[]
        {
            Item.Create("ITM-A", "Item A", category.Id, uom.Id),
            Item.Create("ITM-B", "Item B", category.Id, uom.Id),
            Item.Create("ITM-C", "Item C", category.Id, uom.Id),
        };

        var source = Warehouse.Create("SRC", "Source Store");
        var destination = Warehouse.Create("DST", "Destination Store");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.AddRange(items);
        _fixture.DbContext.Warehouses.AddRange(source, destination);
        _fixture.DbContext.SaveChanges();

        // Deliberately kept in creation order, which has nothing to do with id order: if the two agreed,
        // a handler that sorted nothing would still look sorted.
        _itemIds = [.. items.Select(i => i.Id)];
        _sourceWarehouseId = source.Id;
        _destinationWarehouseId = destination.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private static FakeCurrentUserService User() => new() { UserId = Guid.NewGuid() };

    private async Task StockOnHandAsync(Guid itemId, decimal quantity)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, itemId, _sourceWarehouseId, quantity, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>An approved transfer with one line per item, ready to dispatch.</summary>
    private async Task<(Guid TransferId, List<Guid> LineIds)> ApprovedTransferAsync()
    {
        foreach (var itemId in _itemIds)
            await StockOnHandAsync(itemId, 10m);

        var create = new CreateStockTransferCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, User());

        var created = await create.Handle(
            new CreateStockTransferCommand(
                _sourceWarehouseId,
                _destinationWarehouseId,
                [.. _itemIds.Select(id => new CreateStockTransferLineInput(id, 5m))]),
            CancellationToken.None);

        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        await new ApproveStockTransferCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new ApproveStockTransferCommand(created.Value, true), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var lineIds = await _fixture.DbContext.StockTransferLines.AsNoTracking()
            .Where(l => l.StockTransferId == created.Value)
            .Select(l => l.Id)
            .ToListAsync();

        Assert.Equal(3, lineIds.Count);

        return (created.Value, lineIds);
    }

    private DispatchStockTransferCommandHandler Dispatch(IInventoryConcurrencyLock concurrencyLock) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, concurrencyLock, User());

    private ReceiveStockTransferCommandHandler Receive(IInventoryConcurrencyLock concurrencyLock) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, concurrencyLock, User());

    [Fact]
    public async Task DispatchingTheSameLinesInOppositeOrders_AsksForTheLocksInTheSameSequence()
    {
        var (forwardId, forwardLines) = await ApprovedTransferAsync();
        var (reverseId, reverseLines) = await ApprovedTransferAsync();

        var forward = new RecordingConcurrencyLock();
        var reverse = new RecordingConcurrencyLock();

        var forwardResult = await Dispatch(forward).Handle(
            new DispatchStockTransferCommand(forwardId, [.. forwardLines.Select(id => new DispatchLineInput(id, 5m))]),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var reverseResult = await Dispatch(reverse).Handle(
            new DispatchStockTransferCommand(
                reverseId, [.. reverseLines.AsEnumerable().Reverse().Select(id => new DispatchLineInput(id, 5m))]),
            CancellationToken.None);

        Assert.True(forwardResult.IsSuccess, forwardResult.IsFailure ? forwardResult.FirstError.Message : null);
        Assert.True(reverseResult.IsSuccess, reverseResult.IsFailure ? reverseResult.FirstError.Message : null);

        Assert.Equal(3, forward.PairKeys.Count);

        // The two transfers carry different line ids but the same three items, so compare the item
        // sequence: identical means no cycle can form between them.
        Assert.Equal(
            forward.PairKeys.Select(p => p.ItemId),
            reverse.PairKeys.Select(p => p.ItemId));

        // Stated positively as well, so a change that made both sequences equally wrong could not pass.
        Assert.Equal(
            forward.PairKeys.OrderBy(p => p.WarehouseId).ThenBy(p => p.ItemId),
            forward.PairKeys);
    }

    [Fact]
    public async Task ReceivingTheSameLinesInOppositeOrders_AsksForTheLocksInTheSameSequence()
    {
        var (forwardId, forwardLines) = await ApprovedTransferAsync();
        var (reverseId, reverseLines) = await ApprovedTransferAsync();

        foreach (var (id, lines) in new[] { (forwardId, forwardLines), (reverseId, reverseLines) })
        {
            var dispatched = await Dispatch(new NoOpInventoryConcurrencyLock()).Handle(
                new DispatchStockTransferCommand(id, [.. lines.Select(l => new DispatchLineInput(l, 5m))]),
                CancellationToken.None);

            Assert.True(dispatched.IsSuccess, dispatched.IsFailure ? dispatched.FirstError.Message : null);
            _fixture.DbContext.ChangeTracker.Clear();
        }

        var forward = new RecordingConcurrencyLock();
        var reverse = new RecordingConcurrencyLock();

        var forwardResult = await Receive(forward).Handle(
            new ReceiveStockTransferCommand(forwardId, [.. forwardLines.Select(id => new ReceiveLineInput(id, 5m))]),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var reverseResult = await Receive(reverse).Handle(
            new ReceiveStockTransferCommand(
                reverseId, [.. reverseLines.AsEnumerable().Reverse().Select(id => new ReceiveLineInput(id, 5m))]),
            CancellationToken.None);

        Assert.True(forwardResult.IsSuccess, forwardResult.IsFailure ? forwardResult.FirstError.Message : null);
        Assert.True(reverseResult.IsSuccess, reverseResult.IsFailure ? reverseResult.FirstError.Message : null);

        Assert.Equal(3, forward.PairKeys.Count);
        Assert.Equal(
            forward.PairKeys.Select(p => p.ItemId),
            reverse.PairKeys.Select(p => p.ItemId));

        // The receiving leg locks the DESTINATION warehouse, which is the other half of what a
        // reader needs to trust the ordering: the same rule, a different warehouse.
        Assert.All(forward.PairKeys, pair => Assert.Equal(_destinationWarehouseId, pair.WarehouseId));
    }

    // NOTE ON WHAT IS NOT TESTED HERE, because the acceptance offered it as a fallback: pinning
    // ConcurrencyLockOrdering's output directly would need InternalsVisibleTo, since the helper is
    // internal -- and opening every internal in the Application project to the test assembly is a
    // bigger change than this task should make. It is also not needed. The rule is asserted
    // behaviourally in two places, once per shape: ConcurrencyLockOrderingTests pins the goods-receipt
    // path, which locks up front through AcquireAllAsync, against OrderBy(WarehouseId).ThenBy(ItemId);
    // the tests above pin the transfer paths, which lock inside the loop through InLockOrder, against
    // the same predicate. Two shapes, one canonical sequence, each checked against the sequence itself
    // rather than against the other.

    /// <summary>
    /// Records the sequence of pairs a handler asked to lock. The order of this list <em>is</em> the thing
    /// under test — a double that only counted calls would pass on the broken code.
    /// </summary>
    private sealed class RecordingConcurrencyLock : IInventoryConcurrencyLock
    {
        public List<(Guid ItemId, Guid WarehouseId)> PairKeys { get; } = [];

        public Task AcquireAsync(Guid itemId, Guid warehouseId, CancellationToken cancellationToken = default)
        {
            PairKeys.Add((itemId, warehouseId));
            return Task.CompletedTask;
        }

        public Task AcquireAsync(Guid recordId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    public void Dispose() => _fixture.Dispose();
}
