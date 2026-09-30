using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.Stock;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events.Pharmacy;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-072 (spec §9): the three worklists are a projection the Inventory events keep -- a stock
/// event opens, re-measures or resolves a line; a page only ever reads them.
/// </summary>
public class PharmacyWorklistTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly PharmacyAvailabilityCache _cache;

    public PharmacyWorklistTests() => _cache = new PharmacyAvailabilityCache(_clock);

    private PharmacyStockWorklistProjector Projector() =>
        new(
            new PharmacyStockWorklistEvaluator(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions())),
            _cache, _fixture.DbContext, _fixture.UnitOfWork, NullLogger<PharmacyStockWorklistProjector>.Instance);

    private PharmacyWorklistsQueryHandler Query() => new(_fixture.DbContext, _clock);

    private PharmacyOrderStockWorklistProjector OrderProjector() =>
        new(
            new PharmacyStockWorklistEvaluator(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions())),
            _cache, _fixture.DbContext, _fixture.UnitOfWork, NullLogger<PharmacyOrderStockWorklistProjector>.Instance);

    private async Task QueueAsync(Guid orderId, Guid conceptId, Guid locationId)
    {
        await OrderProjector().Handle(
            new DomainEventNotification<PharmacyOrderQueuedDomainEvent>(
                new PharmacyOrderQueuedDomainEvent(orderId, conceptId, locationId)),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task LowStock_OpensOnAStockEvent_WhenAvailableIsAtTheReorderPoint_AndResolvesWhenAReceiptLiftsIt()
    {
        var world = await BuildWorldAsync();
        _fixture.DbContext.StockParLevels.Add(StockParLevel.Create(world.ItemId, world.WarehouseA, reorderPoint: 10m, parQuantity: 50m));
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 10m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await Raise(InventoryEventTypes.StockIssued, world.ItemId, world.WarehouseA);

        var open = await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock), CancellationToken.None);
        var line = Assert.Single(open.Value);
        Assert.Equal(10m, line.AvailableQuantity);
        Assert.Equal(10m, line.ThresholdQuantity);
        Assert.Equal("LOC-A", line.LocationCode);
        Assert.Equal("Amoxil", line.BrandNameEn);
        Assert.Null(line.ResolvedAt);

        // A redelivered event changes nothing: same line, same detection time.
        await Raise(InventoryEventTypes.StockIssued, world.ItemId, world.WarehouseA);
        var again = await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock), CancellationToken.None);
        Assert.Equal(line.Id, Assert.Single(again.Value).Id);
        Assert.Equal(line.DetectedAt, again.Value[0].DetectedAt);

        // A receipt takes it above the reorder point: the line resolves rather than disappears.
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 30m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        _clock.UtcNow += TimeSpan.FromHours(2);
        await Raise(InventoryEventTypes.GoodsReceived, null, world.WarehouseA);

        var afterReceipt = await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock), CancellationToken.None);
        Assert.Empty(afterReceipt.Value);
        var history = await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock, IncludeResolved: true), CancellationToken.None);
        Assert.Equal(_clock.UtcNow, Assert.Single(history.Value).ResolvedAt);
    }

    [Fact]
    public async Task StockOut_NeedsOpenDemand_AndCountsIt()
    {
        var world = await BuildWorldAsync();
        await _fixture.DbContext.SaveChangesAsync();

        // Nothing on the shelf and nobody waiting: not a worklist line.
        await Raise(InventoryEventTypes.StockIssued, world.ItemId, world.WarehouseA);
        Assert.Empty((await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.StockOut), CancellationToken.None)).Value);

        await AddOpenOrderAsync(world, world.LocationA, requestedQuantity: 30m);
        await AddOpenOrderAsync(world, world.LocationA, requestedQuantity: 12m);
        await Raise(InventoryEventTypes.StockIssued, world.ItemId, world.WarehouseA);

        var line = Assert.Single((await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.StockOut), CancellationToken.None)).Value);
        Assert.Equal(0m, line.AvailableQuantity);
        Assert.Equal(2, line.OpenDemandCount);
        Assert.Equal(42m, line.OpenDemandQuantity);

        // Counts by kind, for the tiles.
        var counts = await new PharmacyWorklistCountsQueryHandler(_fixture.DbContext).Handle(new PharmacyWorklistCountsQuery(), CancellationToken.None);
        Assert.Equal(new PharmacyWorklistCountsDto(0, 0, 1), counts.Value);
    }

    // ---- Demand arriving on an empty shelf (spec §9; HIS-111) ----------------------------------
    //
    // A worklist line needs demand AND a stock figure, and the Inventory-side projector only runs
    // when stock moves. An order written against an already-empty shelf moves nothing, so the
    // shortage stayed invisible until the next unrelated stock event for that item — on a
    // slow-moving medication, days.

    [Fact]
    public async Task AnOrderOnAnEmptyShelf_OpensTheStockOut_WithoutWaitingForStockToMove()
    {
        var world = await BuildWorldAsync();
        await _fixture.DbContext.SaveChangesAsync();

        // The shelf is empty and nothing has moved: no line yet, and no stock event is coming.
        Assert.Empty((await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.StockOut), CancellationToken.None)).Value);

        await AddOpenOrderAsync(world, world.LocationA, requestedQuantity: 30m);
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync();

        await QueueAsync(order.Id, world.ConceptId, world.LocationA);

        var line = Assert.Single((await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.StockOut), CancellationToken.None)).Value);

        Assert.Equal(0m, line.AvailableQuantity);
        Assert.Equal(1, line.OpenDemandCount);
        Assert.Equal(30m, line.OpenDemandQuantity);
    }

    [Fact]
    public async Task TheSameQueuedEventTwice_LeavesOneLine()
    {
        var world = await BuildWorldAsync();
        await _fixture.DbContext.SaveChangesAsync();

        await AddOpenOrderAsync(world, world.LocationA, requestedQuantity: 30m);
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync();

        await QueueAsync(order.Id, world.ConceptId, world.LocationA);
        await QueueAsync(order.Id, world.ConceptId, world.LocationA);

        // No inbox guard, and none needed: the evaluator recomputes the entry rather than applying a
        // delta, so a redelivered event lands on the same row.
        var line = Assert.Single((await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.StockOut), CancellationToken.None)).Value);
        Assert.Equal(1, line.OpenDemandCount);
    }

    [Fact]
    public async Task AQueuedOrderWithNoMedication_TouchesNothing()
    {
        var world = await BuildWorldAsync();
        await _fixture.DbContext.SaveChangesAsync();

        await AddOpenOrderAsync(world, world.LocationA, requestedQuantity: 30m);
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().FirstAsync();

        // An unmapped order cannot be short of anything in particular; it belongs to a different list.
        await OrderProjector().Handle(
            new DomainEventNotification<PharmacyOrderQueuedDomainEvent>(
                new PharmacyOrderQueuedDomainEvent(order.Id, null, world.LocationA)),
            CancellationToken.None);

        Assert.Empty((await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.StockOut), CancellationToken.None)).Value);
    }

    [Fact]
    public async Task NearExpiry_IsOneLinePerLotInsideTheWindow_ResolvedWhenTheLotIsGone()
    {
        var world = await BuildWorldAsync();
        Balance(world.ItemId, world.WarehouseA, world.LotSoon, StockStatus.Available, 6m);
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 40m);
        Balance(world.ItemId, world.WarehouseA, world.LotPast, StockStatus.Available, 3m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // The event names only the lot (an expiry warning); the projector places it through its balances.
        await Projector().Handle(new IntegrationEventNotification(new IntegrationEvent(
            Guid.NewGuid(), InventoryEventTypes.ItemExpiringSoon, 1, _clock.UtcNow, "StockLot", world.LotSoon, Guid.NewGuid(),
            new Dictionary<string, string> { ["stockLotId"] = world.LotSoon.ToString() })), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var open = (await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.NearExpiry), CancellationToken.None)).Value;
        var line = Assert.Single(open);
        Assert.Equal("LOT-SOON", line.LotNumber);
        Assert.Equal(world.LotSoon, line.StockLotId);
        Assert.Equal(6m, line.AvailableQuantity);
        Assert.Equal(60, line.DaysToExpiry);

        // The lot is dispensed out: its line resolves; the good lot never had one.
        var soon = await _fixture.DbContext.StockBalances.SingleAsync(b => b.StockLotId == world.LotSoon);
        _fixture.DbContext.StockBalances.Remove(soon);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        await Raise(InventoryEventTypes.StockIssued, world.ItemId, world.WarehouseA);

        Assert.Empty((await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.NearExpiry), CancellationToken.None)).Value);
    }

    [Fact]
    public async Task Worklists_AreFacilityScoped_AndFilterByLocation()
    {
        var world = await BuildWorldAsync();
        _fixture.DbContext.StockParLevels.Add(StockParLevel.Create(world.ItemId, world.WarehouseA, reorderPoint: 10m, parQuantity: 50m));
        _fixture.DbContext.StockParLevels.Add(StockParLevel.Create(world.ItemId, world.WarehouseC, reorderPoint: 10m, parQuantity: 50m));
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 5m);
        Balance(world.ItemId, world.WarehouseC, world.LotGood, StockStatus.Available, 5m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await Raise(InventoryEventTypes.StockIssued, world.ItemId, world.WarehouseA);
        await Raise(InventoryEventTypes.StockIssued, world.ItemId, world.WarehouseC);

        var all = (await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock), CancellationToken.None)).Value;
        Assert.Equal(2, all.Count);

        var north = (await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock) { FacilityId = world.FacilityNorth }, CancellationToken.None)).Value;
        Assert.Equal("LOC-A", Assert.Single(north).LocationCode);

        var atC = (await Query().Handle(new PharmacyWorklistsQuery(PharmacyStockWorklistKind.LowStock, world.LocationC), CancellationToken.None)).Value;
        Assert.Equal("LOC-C", Assert.Single(atC).LocationCode);
    }

    [Fact]
    public async Task AnUnrelatedEvent_TouchesNothing()
    {
        var world = await BuildWorldAsync();
        _fixture.DbContext.StockParLevels.Add(StockParLevel.Create(world.ItemId, world.WarehouseA, reorderPoint: 10m, parQuantity: 50m));
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 5m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await Raise(InventoryEventTypes.PurchaseOrderApproved, world.ItemId, world.WarehouseA);

        Assert.Empty(await _fixture.DbContext.PharmacyStockWorklistItems.AsNoTracking().ToListAsync());
    }

    // ---- Helpers -------------------------------------------------------------------------------

    private async Task Raise(string eventType, Guid? itemId, Guid warehouseId)
    {
        var payload = new Dictionary<string, string> { ["warehouseId"] = warehouseId.ToString() };
        if (itemId is { } id)
            payload["itemId"] = id.ToString();

        await Projector().Handle(
            new IntegrationEventNotification(new IntegrationEvent(
                Guid.NewGuid(), eventType, 1, _clock.UtcNow, "InventoryTransaction", Guid.NewGuid(), Guid.NewGuid(), payload)),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private void Balance(Guid itemId, Guid warehouseId, Guid lotId, StockStatus status, decimal quantity) =>
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(itemId, warehouseId, null, lotId, status, quantity));

    private async Task AddOpenOrderAsync(PharmacyStockTestWorld.World world, Guid locationId, decimal requestedQuantity)
    {
        var db = _fixture.DbContext;
        var pharmacist = AppUser.Create("pharmacist-" + Guid.NewGuid().ToString("N")[..6], "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create($"p{Guid.NewGuid():N}@example.test"));
        db.AppUsers.Add(pharmacist);
        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();
        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);
        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS", new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();
        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1), _clock.UtcNow,
            world.ConceptId, requestedQuantity: requestedQuantity);
        order.AssignToLocation(locationId);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
    }

    private Task<PharmacyStockTestWorld.World> BuildWorldAsync() => PharmacyStockTestWorld.BuildAsync(_fixture);

    public void Dispose() => _fixture.Dispose();
}
