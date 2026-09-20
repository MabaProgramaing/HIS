using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Stock;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-072 (spec §8.1, §9): the availability panel reads the six figures off Inventory's read
/// models -- a quarantined lot is never available, stock on its way in is in transit -- and offers
/// other locations only inside what the caller may see.
/// </summary>
public class PharmacyAvailabilityTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private PharmacyAvailabilityQueryHandler Handler(IPharmacyAvailabilityCache? cache = null) =>
        new(
            _fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext),
            cache ?? new PharmacyAvailabilityCache(_clock), _clock, Options.Create(new PharmacyOptions()), new FakeCurrentUserService { UserId = Guid.NewGuid() });

    [Fact]
    public async Task Availability_SplitsTheSixFigures_AndKeepsQuarantinedAndExpiredOutOfAvailable()
    {
        var world = await BuildWorldAsync();

        // 40 available (two lots), 10 reserved, 15 quarantined, 5 damaged, 3 expired by status, and a
        // lot past its date sitting as "available" (7) -- plus 12 on a dispatched transfer inbound.
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 30m);
        Balance(world.ItemId, world.WarehouseA, world.LotSoon, StockStatus.Available, 10m);
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Reserved, 10m);
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Quarantine, 15m);
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Damaged, 5m);
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Expired, 3m);
        Balance(world.ItemId, world.WarehouseA, world.LotPast, StockStatus.Available, 7m);

        var transfer = StockTransfer.Create(_ => "TRF-1", world.WarehouseB, world.WarehouseA);
        var line = transfer.AddLine(world.ItemId, 12m);
        transfer.Submit();
        transfer.RecordApprovalOutcome(true);
        transfer.RecordDispatch(line.Id, 12m);
        transfer.MarkDispatched(Guid.NewGuid(), _clock.UtcNow);
        _fixture.DbContext.StockTransfers.Add(transfer);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(new PharmacyAvailabilityQuery(world.LocationA, world.ConceptId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var product = Assert.Single(result.Value.Products);
        Assert.Equal(new StockQuantitiesDto(Available: 40m, Reserved: 10m, Quarantined: 15m, Damaged: 5m, Expired: 10m, InTransit: 12m), product.Quantities);
        Assert.Equal(400m, product.AvailableDispensingUnits);

        // Eligible lots: the expired one is out, FEFO puts the soon-to-expire lot first and flags it.
        Assert.Equal(["LOT-SOON", "LOT-GOOD"], product.EligibleLots.Select(l => l.LotNumber).ToList());
        Assert.True(product.EligibleLots[0].IsFefoSuggestion);
        Assert.True(product.EligibleLots[0].IsNearExpiry);
        Assert.False(product.EligibleLots[1].IsNearExpiry);
        Assert.Equal("Acme Pharma", product.EligibleLots[0].ManufacturerName);
        Assert.Equal(100m, product.EligibleLots[0].AvailableDispensingUnits);
    }

    [Fact]
    public async Task Availability_ARecallBlockedLot_CountsAsQuarantined_NotAvailable()
    {
        var world = await BuildWorldAsync();
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 20m);
        Balance(world.ItemId, world.WarehouseA, world.LotRecalled, StockStatus.Available, 8m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Handler().Handle(new PharmacyAvailabilityQuery(world.LocationA, MedicationProductId: world.ProductId), CancellationToken.None);

        var product = Assert.Single(result.Value.Products);
        Assert.Equal(20m, product.Quantities.Available);
        Assert.Equal(8m, product.Quantities.Quarantined);
        Assert.DoesNotContain(product.EligibleLots, l => l.LotNumber == "LOT-RECALLED");
    }

    [Fact]
    public async Task Availability_OtherLocations_AreOfferedOnlyInsideTheCallersFacility()
    {
        var world = await BuildWorldAsync();
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 1m);
        Balance(world.ItemId, world.WarehouseB, world.LotGood, StockStatus.Available, 25m);
        Balance(world.ItemId, world.WarehouseC, world.LotGood, StockStatus.Available, 40m);
        Balance(world.ItemId, world.WarehouseC, world.LotGood, StockStatus.Quarantine, 100m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var unrestricted = await Handler().Handle(new PharmacyAvailabilityQuery(world.LocationA, world.ConceptId), CancellationToken.None);
        var alternatives = Assert.Single(unrestricted.Value.Products).AlternativeLocations;
        Assert.Equal(["LOC-C", "LOC-B"], alternatives.Select(a => a.LocationCode).ToList());
        Assert.Equal(40m, alternatives[0].AvailableQuantity);

        // The scope behaviour pins a restricted caller to their facility; the other facility's
        // pharmacy is not offered, however much it holds.
        var restricted = await Handler().Handle(
            new PharmacyAvailabilityQuery(world.LocationA, world.ConceptId) { FacilityId = world.FacilityNorth }, CancellationToken.None);
        var inside = Assert.Single(restricted.Value.Products).AlternativeLocations;
        Assert.Equal(["LOC-B"], inside.Select(a => a.LocationCode).ToList());
    }

    [Fact]
    public async Task Availability_IsServedFromTheCache_ForThirtySeconds_UntilAStockEventInvalidatesIt()
    {
        var world = await BuildWorldAsync();
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 20m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var cache = new PharmacyAvailabilityCache(_clock);
        var first = await Handler(cache).Handle(new PharmacyAvailabilityQuery(world.LocationA, world.ConceptId), CancellationToken.None);
        Assert.Equal(20m, first.Value.Products[0].Quantities.Available);

        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 5m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _clock.UtcNow += TimeSpan.FromSeconds(10);
        var cached = await Handler(cache).Handle(new PharmacyAvailabilityQuery(world.LocationA, world.ConceptId), CancellationToken.None);
        Assert.Equal(20m, cached.Value.Products[0].Quantities.Available);

        // A stock event for the warehouse goes through the projector, which drops the cache.
        var projector = new PharmacyStockWorklistProjector(
            new PharmacyStockWorklistEvaluator(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions())),
            cache, _fixture.DbContext, _fixture.UnitOfWork, NullLogger<PharmacyStockWorklistProjector>.Instance);
        await projector.Handle(
            new IntegrationEventNotification(StockEvent(InventoryEventTypes.StockIssued, world.ItemId, world.WarehouseA)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var fresh = await Handler(cache).Handle(new PharmacyAvailabilityQuery(world.LocationA, world.ConceptId), CancellationToken.None);
        Assert.Equal(25m, fresh.Value.Products[0].Quantities.Available);

        _clock.UtcNow += TimeSpan.FromSeconds(31);
        Balance(world.ItemId, world.WarehouseA, world.LotGood, StockStatus.Available, 1m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        var expired = await Handler(cache).Handle(new PharmacyAvailabilityQuery(world.LocationA, world.ConceptId), CancellationToken.None);
        Assert.Equal(26m, expired.Value.Products[0].Quantities.Available);
    }

    // ---- Helpers -------------------------------------------------------------------------------

    internal static IntegrationEvent StockEvent(string eventType, Guid itemId, Guid warehouseId) =>
        new(
            Guid.NewGuid(), eventType, 1, DateTimeOffset.UtcNow, "InventoryTransaction", Guid.NewGuid(), Guid.NewGuid(),
            new Dictionary<string, string> { ["itemId"] = itemId.ToString(), ["warehouseId"] = warehouseId.ToString(), ["quantity"] = "1" });

    private void Balance(Guid itemId, Guid warehouseId, Guid lotId, StockStatus status, decimal quantity) =>
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(itemId, warehouseId, null, lotId, status, quantity));

    private Task<PharmacyStockTestWorld.World> BuildWorldAsync() => PharmacyStockTestWorld.BuildAsync(_fixture);

    public void Dispose() => _fixture.Dispose();
}
