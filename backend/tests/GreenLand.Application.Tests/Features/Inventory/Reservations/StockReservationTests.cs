using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reservations;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.Reservations;

/// <summary>
/// Covers the spec's "Reservation Race" requirement: constrained stock must never be promised twice.
/// </summary>
public class StockReservationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 8, 28, 12, 0, 0, TimeSpan.Zero));

    private readonly Guid _itemId;
    private readonly Guid _warehouseId;

    public StockReservationTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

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

    private CreateStockReservationCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock,
            _fixture.DocumentNumberGenerator, new FakeCurrentUserService { UserId = Guid.NewGuid() });

    private async Task<decimal> BalanceAsync(StockStatus status) =>
        await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == _itemId && b.WarehouseId == _warehouseId && b.StockStatus == status)
            .SumAsync(b => b.QuantityOnHand);

    private CreateStockReservationCommand Reserve(decimal quantity, ReservationStrength strength = ReservationStrength.Hard) =>
        new(_itemId, _warehouseId, quantity, ReservationType.Procedure, strength);

    [Fact]
    public async Task Create_HardReservation_MovesStockIntoReserved()
    {
        await StockOnHandAsync(10m);

        var result = await CreateHandler().Handle(Reserve(4m), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(4m, await BalanceAsync(StockStatus.Reserved));
    }

    [Fact]
    public async Task Create_SoftReservation_WithholdsNothing()
    {
        await StockOnHandAsync(10m);

        var result = await CreateHandler().Handle(Reserve(4m, ReservationStrength.Soft), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Reserved));
    }

    [Fact]
    public async Task Create_SoftReservation_IsAllowedBeyondAvailableStock()
    {
        await StockOnHandAsync(3m);

        // Soft is a planning marker, so over-booking is meaningful rather than an error.
        var result = await CreateHandler().Handle(Reserve(10m, ReservationStrength.Soft), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Create_BeyondAvailableStock_IsRejected()
    {
        await StockOnHandAsync(3m);

        var result = await CreateHandler().Handle(Reserve(4m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Reservation.InsufficientAvailableStock", result.FirstError.Code);
    }

    [Fact]
    public async Task Create_TwoReservationsOfConstrainedStock_DoesNotDoubleAllocate()
    {
        await StockOnHandAsync(5m);

        // Each reservation is legal alone; together they exceed what exists. The second must see the
        // first's hold and be refused -- the spec's "Reservation Race".
        var first = await CreateHandler().Handle(Reserve(3m), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CreateHandler().Handle(Reserve(3m), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("Reservation.InsufficientAvailableStock", second.FirstError.Code);

        Assert.Equal(2m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(3m, await BalanceAsync(StockStatus.Reserved));
    }

    [Fact]
    public async Task Create_ExpiryInThePast_IsRejected()
    {
        await StockOnHandAsync(10m);

        var command = new CreateStockReservationCommand(
            _itemId, _warehouseId, 4m, ReservationType.Patient, ExpiresAt: _clock.UtcNow.AddHours(-1));

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Reservation.ExpiryInPast", result.FirstError.Code);
    }

    [Fact]
    public async Task Release_ReturnsTheHeldStockToAvailable()
    {
        await StockOnHandAsync(10m);
        var created = await CreateHandler().Handle(Reserve(4m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ReleaseStockReservationCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock);

        var result = await handler.Handle(new ReleaseStockReservationCommand(created.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Reserved));
    }

    [Fact]
    public async Task Issue_DrawsStraightOutOfReserved()
    {
        await StockOnHandAsync(10m);
        var created = await CreateHandler().Handle(Reserve(4m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ConvertReservationToIssueCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock);

        var result = await handler.Handle(new ConvertReservationToIssueCommand(created.Value, 4m), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // The issue came out of Reserved, never passing back through Available where someone else
        // could have taken it.
        Assert.Equal(6m, await BalanceAsync(StockStatus.Available));
        Assert.Equal(0m, await BalanceAsync(StockStatus.Reserved));

        var reservation = await _fixture.DbContext.StockReservations.AsNoTracking().FirstAsync(r => r.Id == created.Value);
        Assert.Equal(ReservationStatus.Consumed, reservation.Status);
    }

    [Fact]
    public async Task Issue_PartialAmount_LeavesTheReservationActive()
    {
        await StockOnHandAsync(10m);
        var created = await CreateHandler().Handle(Reserve(4m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ConvertReservationToIssueCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock);

        var result = await handler.Handle(new ConvertReservationToIssueCommand(created.Value, 3m), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var reservation = await _fixture.DbContext.StockReservations.AsNoTracking().FirstAsync(r => r.Id == created.Value);
        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.Equal(1m, reservation.Quantity - reservation.ConsumedQuantity);
        Assert.Equal(1m, await BalanceAsync(StockStatus.Reserved));
    }

    [Fact]
    public async Task Issue_MoreThanWasReserved_IsRejected()
    {
        await StockOnHandAsync(10m);
        var created = await CreateHandler().Handle(Reserve(4m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ConvertReservationToIssueCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock);

        var result = await handler.Handle(new ConvertReservationToIssueCommand(created.Value, 6m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Reservation.InsufficientStock", result.FirstError.Code);
    }

    [Fact]
    public async Task ExpireStale_ReleasesLapsedReservationsOnly()
    {
        await StockOnHandAsync(10m);

        var expiring = await CreateHandler().Handle(
            new CreateStockReservationCommand(_itemId, _warehouseId, 3m, ReservationType.Patient,
                ExpiresAt: _clock.UtcNow.AddHours(1)),
            CancellationToken.None);
        Assert.True(expiring.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var openEnded = await CreateHandler().Handle(Reserve(2m), CancellationToken.None);
        Assert.True(openEnded.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(5m, await BalanceAsync(StockStatus.Reserved));

        _clock.UtcNow = _clock.UtcNow.AddHours(2);

        var handler = new ExpireStaleReservationsCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock);

        var result = await handler.Handle(new ExpireStaleReservationsCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value);

        // Only the lapsed hold came back; the open-ended one is untouched.
        Assert.Equal(2m, await BalanceAsync(StockStatus.Reserved));
        Assert.Equal(8m, await BalanceAsync(StockStatus.Available));

        var expired = await _fixture.DbContext.StockReservations.AsNoTracking().FirstAsync(r => r.Id == expiring.Value);
        Assert.Equal(ReservationStatus.Expired, expired.Status);
    }

    [Fact]
    public async Task RequestSweep_RunsTheSweepInsideTheTransactionItWasGiven()
    {
        await StockOnHandAsync(10m);

        var expiring = await CreateHandler().Handle(
            new CreateStockReservationCommand(_itemId, _warehouseId, 3m, ReservationType.Patient,
                ExpiresAt: _clock.UtcNow.AddHours(1)),
            CancellationToken.None);
        Assert.True(expiring.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        _clock.UtcNow = _clock.UtcNow.AddHours(2);

        // The on-demand endpoint's command is run the way the pipeline runs it -- inside a transaction
        // the behaviour already opened. It used to dispatch the sweep through ISender, which re-entered
        // the pipeline and tried to begin a second transaction on the same connection.
        var handler = new RequestReservationExpirySweepCommandHandler(
            new ExpireStaleReservationsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.ConcurrencyLock));

        var result = await _fixture.UnitOfWork.ExecuteInTransactionAsync(
            ct => handler.Handle(new RequestReservationExpirySweepCommand(), ct), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Code : string.Empty);
        Assert.Equal(1, result.Value);
        Assert.Equal(0m, await BalanceAsync(StockStatus.Reserved));
        Assert.Equal(10m, await BalanceAsync(StockStatus.Available));
    }

    [Fact]
    public async Task Coverage_ReportsHoldsAndAvailableToPromise()
    {
        await StockOnHandAsync(10m);
        await CreateHandler().Handle(Reserve(4m), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        await CreateHandler().Handle(Reserve(2m, ReservationStrength.Soft), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetReservationCoverageQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new GetReservationCoverageQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var coverage = Assert.Single(result.Value);

        Assert.Equal(6m, coverage.AvailableQuantity);
        Assert.Equal(4m, coverage.HardReservedQuantity);
        Assert.Equal(2m, coverage.SoftReservedQuantity);

        // The hard hold already left Available, so only the soft claim is netted off again.
        Assert.Equal(4m, coverage.AvailableToPromise);
        Assert.Equal(2, coverage.ActiveReservationCount);
    }

    public void Dispose() => _fixture.Dispose();
}
