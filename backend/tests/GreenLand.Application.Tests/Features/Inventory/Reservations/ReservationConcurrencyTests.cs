using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reservations;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Reservations;

/// <summary>
/// The reservation race, run as an actual race.
///
/// <c>StockReservationTests.Create_TwoReservationsOfConstrainedStock_DoesNotDoubleAllocate</c>
/// already covers this sequentially, and passes: the second caller reads the first caller's hold and
/// is refused. What it cannot cover is two callers arriving at once, because it runs on SQLite with
/// <see cref="NoOpInventoryConcurrencyLock"/> -- SQLite cannot execute
/// <c>pg_advisory_xact_lock</c>, so every "lock first, then read" comment in the inventory code has
/// been an assertion nothing checked.
///
/// These run on a real Postgres, on two independent connections, inside real transactions -- the
/// shape <c>TransactionBehavior</c> produces in production. Handler tests elsewhere call handlers
/// directly and so have no ambient transaction at all, which matters here: a transaction-scoped
/// advisory lock taken outside a transaction is released immediately and protects nothing.
/// </summary>
public class ReservationConcurrencyTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 9, 6, 12, 0, 0, TimeSpan.Zero));

    private Guid _itemId;
    private Guid _warehouseId;

    public async Task InitializeAsync()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>Puts stock on hand as Available, the way an inspected receipt would.</summary>
    private async Task StockOnHandAsync(decimal quantity)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// One reservation attempt on its own connection, wrapped exactly as TransactionBehavior wraps a
    /// command in production. The barrier makes the callers arrive together rather than in whatever
    /// order the thread pool happens to start them.
    ///
    /// `Task.Run` is not decoration: `Barrier.SignalAndWait` blocks, and an async method runs
    /// synchronously up to its first await, so calling this directly would block the caller on the
    /// barrier before the other participants had been started at all.
    /// </summary>
    private Task<Result<Guid>> ReserveConcurrentlyAsync(Guid itemId, decimal quantity, Barrier barrier) =>
        Task.Run(async () =>
        {
            var scope = _fixture.CreateScope();

            var handler = new CreateStockReservationCommandHandler(
                scope.UnitOfWork,
                scope.DbContext,
                _clock,
                scope.ConcurrencyLock,
                scope.DocumentNumberGenerator,
                new FakeCurrentUserService { UserId = Guid.NewGuid() });

            var command = new CreateStockReservationCommand(
                itemId, _warehouseId, quantity, ReservationType.Procedure, ReservationStrength.Hard);

            barrier.SignalAndWait();

            return await scope.UnitOfWork.ExecuteInTransactionAsync(
                ct => handler.Handle(command, ct), CancellationToken.None);
        });

    private async Task<decimal> BalanceAsync(StockStatus status)
    {
        // A fresh context: the fixture's own has seen none of the work the scopes committed.
        var scope = _fixture.CreateScope();

        return await scope.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);
    }

    /// <summary>
    /// States the contract in its simplest form. Note that this one does <em>not</em> reliably fail
    /// when the lock is removed -- swapping in <see cref="NoOpInventoryConcurrencyLock"/> leaves it
    /// green, because two callers usually serialise on their own. <see
    /// cref="ManySimultaneousReservations_NeverPromiseMoreThanExists"/> is the test with teeth; this
    /// one is here to be read.
    /// </summary>
    [RequiresPostgresFact]
    public async Task TwoSimultaneousReservationsOfTheLastUnits_OnlyOneSucceeds()
    {
        await StockOnHandAsync(5m);

        // Three each: either alone fits, together they do not.
        using var barrier = new Barrier(2);

        var first = ReserveConcurrentlyAsync(_itemId, 3m, barrier);
        var second = ReserveConcurrentlyAsync(_itemId, 3m, barrier);

        var results = await Task.WhenAll(first, second);

        Assert.Equal(1, results.Count(r => r.IsSuccess));

        var failure = Assert.Single(results, r => r.IsFailure);
        Assert.Equal("Reservation.InsufficientAvailableStock", failure.FirstError.Code);

        // The decisive assertion: 3 held and 2 free, never 6 held out of 5.
        Assert.Equal(3m, await BalanceAsync(StockStatus.Reserved));
        Assert.Equal(2m, await BalanceAsync(StockStatus.Available));
    }

    /// <summary>
    /// The one that actually detects a missing lock: verified by swapping
    /// <see cref="NoOpInventoryConcurrencyLock"/> into the fixture, at which point eight callers
    /// promise more stock than exists and this fails. Enough contenders that the race window cannot
    /// be missed by luck.
    /// </summary>
    [RequiresPostgresFact]
    public async Task ManySimultaneousReservations_NeverPromiseMoreThanExists()
    {
        await StockOnHandAsync(10m);

        // Eight callers wanting two each: at most five can be satisfied out of ten.
        const int callers = 8;
        using var barrier = new Barrier(callers);

        var attempts = Enumerable.Range(0, callers)
            .Select(_ => ReserveConcurrentlyAsync(_itemId, 2m, barrier))
            .ToArray();

        var results = await Task.WhenAll(attempts);

        var granted = results.Count(r => r.IsSuccess);

        Assert.Equal(5, granted);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Reserved));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Available));
    }

    [RequiresPostgresFact]
    public async Task ReservationsOnDifferentItems_DoNotBlockEachOther()
    {
        // The lock is keyed on (item, warehouse). If it were keyed on nothing -- or on the warehouse
        // alone -- this would still pass, but the module would serialise every reservation in the
        // hospital behind one another. Both must succeed, and they must both hold their stock.
        await StockOnHandAsync(5m);

        var otherItem = Item.Create("ITEM2", "Item Two",
            _fixture.DbContext.ItemCategories.Single().Id,
            _fixture.DbContext.UnitsOfMeasure.Single().Id);

        _fixture.DbContext.Items.Add(otherItem);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var otherReceipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, otherItem.Id, _warehouseId, 5m, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(otherReceipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, otherReceipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        using var barrier = new Barrier(2);

        var mine = ReserveConcurrentlyAsync(_itemId, 5m, barrier);
        var theirs = ReserveConcurrentlyAsync(otherItem.Id, 5m, barrier);

        var results = await Task.WhenAll(mine, theirs);

        Assert.All(results, r => Assert.True(r.IsSuccess, r.IsFailure ? r.FirstError.Code : null));
    }

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
