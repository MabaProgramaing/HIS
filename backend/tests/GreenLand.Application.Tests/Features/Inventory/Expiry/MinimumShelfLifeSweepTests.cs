using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Expiry;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Expiry;

/// <summary>
/// The one outbox-wired inventory event that nothing raised (HIS-218).
///
/// <para>
/// <b>The whole chain existed except its first link.</b> <c>AlertCatalog</c> carries the entry, the envelope
/// builder is registered, and <c>MinimumShelfLifeViolationToOutboxHandler</c> subscribes and publishes — but
/// <c>MinimumShelfLifeViolationDetectedDomainEvent</c> had <b>no raise site</b>, alone among the 46 inventory
/// events wired to the outbox. So an administrator could configure an alert rule for something that could not
/// occur, and the rules page offered it.
/// </para>
///
/// <para>
/// <b>The silence mattered because the refusal already worked.</b> <c>PickLotSuggestionService</c> declines
/// such a batch with <c>LotIneligibilityReason.BelowMinimumShelfLife</c>, so the stock was being quietly
/// refused at pick time while nobody was told to rotate, redistribute or dispose of it — and it sat until it
/// expired.
/// </para>
///
/// <para>
/// <b>Raised from a sweep, not the pick path, and the sibling is why.</b> <c>PickLotSuggestionService</c> is a
/// query: raising there would alert every time somebody looked. <c>SweepStockExpiryCommand</c> next door
/// already solved this exact shape for expiry, including firing on the <b>crossing</b> rather than inside the
/// window, and this follows it — see <see cref="ABatchBelowTheMinimumForASecondDay_DoesNotAlertAgain"/>.
/// </para>
/// </summary>
public class MinimumShelfLifeSweepTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 6, 0, 0, TimeSpan.Zero));

    private static readonly DateOnly Today = new(2026, 6, 15);

    private readonly Guid _warehouseId;
    private readonly Guid _otherWarehouseId;
    private readonly Guid _itemId;

    public MinimumShelfLifeSweepTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var other = Warehouse.Create("WH2", "Warehouse Two");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.AddRange(warehouse, other);
        _fixture.DbContext.SaveChanges();

        var item = Item.Create("ITM1", "Item One", category.Id, uom.Id);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _warehouseId = warehouse.Id;
        _otherWarehouseId = other.Id;
        _itemId = item.Id;
    }

    private void SeedPolicy(
        int? minimumShelfLifeDays,
        bool block = true,
        Guid? warehouseId = null,
        Guid? itemCategoryId = null,
        bool active = true)
    {
        var policy = PickingStrategyPolicy.Create(
            PickingStrategy.Fefo, itemCategoryId, warehouseId, facilityId: null,
            minimumShelfLifeDays: minimumShelfLifeDays, blockBelowMinimumShelfLife: block);

        if (!active)
            policy.Deactivate();

        _fixture.DbContext.PickingStrategyPolicies.Add(policy);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private StockLot SeedLot(int daysUntilExpiry, decimal quantityOnHand = 100m, Guid? warehouseId = null)
    {
        var lot = StockLot.Create(_itemId, $"LOT-{Guid.NewGuid():N}"[..12], Today.AddDays(daysUntilExpiry));

        _fixture.DbContext.StockLots.Add(lot);
        _fixture.DbContext.SaveChanges();

        if (quantityOnHand > 0)
        {
            _fixture.DbContext.StockBalances.Add(StockBalance.Create(
                _itemId, warehouseId ?? _warehouseId, null, lot.Id, StockStatus.Available, quantityOnHand));
            _fixture.DbContext.SaveChanges();
        }

        _fixture.DbContext.ChangeTracker.Clear();

        return lot;
    }

    private async Task<int> SweepAsync()
    {
        var result = await new SweepMinimumShelfLifeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new SweepMinimumShelfLifeCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    // ---- (a) the crossing raises exactly once --------------------------------------------------------

    [Fact]
    public async Task ABatchCrossingTheMinimum_RaisesTheEventOnce()
    {
        // Required 30, so the first day the pick path would refuse it is 29 remaining: its test is
        // `remaining < required`. That day is the event.
        SeedPolicy(minimumShelfLifeDays: 30);
        SeedLot(29);

        Assert.Equal(1, await SweepAsync());
    }

    [Fact]
    public async Task ABatchBelowTheMinimumForASecondDay_DoesNotAlertAgain()
    {
        // (c) The noise argument, and the sibling's own idiom: crossing the threshold is the event, not
        // sitting inside it. A batch at 28 days against a 30-day minimum crossed yesterday.
        SeedPolicy(minimumShelfLifeDays: 30);
        SeedLot(28);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task RunningTheSweepTwiceOnTheCrossingDay_RaisesTwice_BecauseTheDayIsTheKey()
    {
        // Honest about the guarantee: idempotence here is per DAY, exactly as the expiry sibling's is. Two
        // sweeps in one day each see the same crossing. The hosted service runs hourly, so this is a real
        // property and not a hypothetical -- recorded rather than papered over, because the alternative is a
        // stored "already alerted" flag, which is the second source of truth HIS-210 and HIS-211 argue against.
        SeedPolicy(minimumShelfLifeDays: 30);
        SeedLot(29);

        Assert.Equal(1, await SweepAsync());
        Assert.Equal(1, await SweepAsync());
    }

    // ---- (d) nothing above the threshold, and nothing without a policy -------------------------------

    [Fact]
    public async Task ABatchAboveTheMinimum_RaisesNothing()
    {
        SeedPolicy(minimumShelfLifeDays: 30);
        SeedLot(60);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task ABatchExactlyAtTheMinimum_RaisesNothing_BecauseThePickPathStillAcceptsIt()
    {
        // The boundary, and it is the one that has to match the refusal: `remaining < required` means 30
        // remaining against a 30-day minimum is still pickable. Alerting here would report a batch nobody
        // is refusing.
        SeedPolicy(minimumShelfLifeDays: 30);
        SeedLot(30);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task WithNoPolicyConfiguringAMinimum_NothingIsRaised()
    {
        // No policy at all, and a policy that sets a strategy but no minimum: neither is a requirement, so
        // there is nothing to fall below.
        SeedLot(1);
        Assert.Equal(0, await SweepAsync());

        SeedPolicy(minimumShelfLifeDays: null);
        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task AnInactivePolicy_IsIgnored()
    {
        SeedPolicy(minimumShelfLifeDays: 30, active: false);
        SeedLot(29);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task AnExpiredBatch_IsLeftToTheExpirySweep()
    {
        // A lot with no days left is excluded at pick time before the minimum is consulted, and the expiry
        // sweep already reports it. Alerting here would double-report the same batch under two names.
        SeedPolicy(minimumShelfLifeDays: 30);
        SeedLot(0);
        SeedLot(-5);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task APolicyRequiringOneDay_NeverFires()
    {
        // Its crossing day is `remaining == 0`, which is expired. Stated as a test because the arithmetic
        // is not obvious and a future "fix" to make it fire would start double-reporting expiries.
        SeedPolicy(minimumShelfLifeDays: 1);
        SeedLot(0);

        Assert.Equal(0, await SweepAsync());
    }

    [Fact]
    public async Task ABatchWithNoStockOnHand_RaisesNothing()
    {
        // Same reasoning the expiry sweep gives: a batch that was fully consumed is not a problem, and
        // raising it would bury the ones that are.
        SeedPolicy(minimumShelfLifeDays: 30);
        SeedLot(29, quantityOnHand: 0m);

        Assert.Equal(0, await SweepAsync());
    }

    // ---- the horizon, which the fixed-threshold sibling did not need ---------------------------------

    [Fact]
    public async Task APolicyRequiringMoreThanNinetyDays_IsStillSeen()
    {
        // The sibling's horizon is its largest fixed threshold, 90 days. A 180-day minimum crosses at 179,
        // which that window would never reach -- so this sweep derives its horizon from the policies.
        SeedPolicy(minimumShelfLifeDays: 180);
        SeedLot(179);

        Assert.Equal(1, await SweepAsync());
    }

    // ---- the policy that applies is the one the PICK path would apply --------------------------------

    [Fact]
    public async Task TheMostSpecificPolicyWins_SoTheAlertAgreesWithTheRefusal()
    {
        // A blanket 30-day rule and a warehouse-specific 60-day rule. The warehouse one is more specific, so
        // the pick path uses 60 -- and the alert must fire on 59, not on 29, or it reports a threshold nobody
        // is enforcing.
        SeedPolicy(minimumShelfLifeDays: 30);
        SeedPolicy(minimumShelfLifeDays: 60, warehouseId: _warehouseId);

        SeedLot(59);

        Assert.Equal(1, await SweepAsync());
    }

    [Fact]
    public async Task ADifferentWarehousesStock_UsesItsOwnPolicy()
    {
        // The requirement depends on where the stock sits, which is why the sweep walks balances rather than
        // lots: the same batch can be inside one site's minimum and outside another's.
        SeedPolicy(minimumShelfLifeDays: 60, warehouseId: _warehouseId);
        SeedPolicy(minimumShelfLifeDays: 30, warehouseId: _otherWarehouseId);

        SeedLot(29, warehouseId: _otherWarehouseId);

        Assert.Equal(1, await SweepAsync());
    }

    // ---- (b) it reaches the outbox through the existing handler --------------------------------------

    [Fact]
    public async Task TheEventReachesTheOutboxAsAVersionedIntegrationEvent()
    {
        // The point of the whole task is the chain, so this asserts the PUBLISHED integration event rather
        // than the domain event: the catalogue entry, the envelope builder and the outbox handler were all
        // already present and only the raise was missing.
        var publisher = new RecordingIntegrationEventPublisher();
        var correlation = new FakeCorrelationContext();
        var currentUser = new FakeCurrentUserService { UserId = Guid.CreateVersion7() };

        var outbox = new DomainEventOutboxPublisher(
            publisher, new OutboxStaging(), [new InventoryEnvelopeSource()], new NoOpPublisher(),
            _fixture.DbContext, new FakeDateTimeProvider(), correlation, currentUser);

        var lot = StockLot.Create(_itemId, "LOT-CHAIN", Today.AddDays(29));
        lot.RaiseMinimumShelfLifeViolation(_warehouseId, remainingShelfLifeDays: 29, requiredShelfLifeDays: 30, blocked: true);

        var domainEvent = Assert.Single(lot.DomainEvents.OfType<MinimumShelfLifeViolationDetectedDomainEvent>());

        await new MinimumShelfLifeViolationToOutboxHandler(outbox).Handle(
            new DomainEventNotification<MinimumShelfLifeViolationDetectedDomainEvent>(domainEvent),
            CancellationToken.None);

        var published = Assert.Single(publisher.Published);

        Assert.Equal(1, published.SchemaVersion);
        Assert.Equal(correlation.CorrelationId, published.CorrelationId);
        Assert.NotEqual(Guid.Empty, published.EventId);
    }

    [Fact]
    public void TheRaisedEventCarriesWhatAnAlertNeedsToBeActionable()
    {
        // The payload is what a storekeeper acts on: which batch, where it is, how long is left and how long
        // was required. Without the required figure the alert cannot say by how much the batch misses.
        var lot = StockLot.Create(_itemId, "LOT-PAYLOAD", Today.AddDays(29));

        lot.RaiseMinimumShelfLifeViolation(_warehouseId, remainingShelfLifeDays: 29, requiredShelfLifeDays: 30, blocked: true);

        var e = Assert.Single(lot.DomainEvents.OfType<MinimumShelfLifeViolationDetectedDomainEvent>());

        Assert.Equal(_itemId, e.ItemId);
        Assert.Equal(_warehouseId, e.WarehouseId);
        Assert.Equal(lot.Id, e.StockLotId);
        Assert.Equal("LOT-PAYLOAD", e.LotNumber);
        Assert.Equal(Today.AddDays(29), e.ExpiryDate);
        Assert.Equal(29, e.RemainingShelfLifeDays);
        Assert.Equal(30, e.RequiredShelfLifeDays);
    }

    // ---- (e) the pick-time refusal is unchanged -------------------------------------------------------

    [Fact]
    public async Task ThePickTimeRefusalIsUnchanged()
    {
        // This task adds the telling, not a new refusal. A batch below the minimum is still declined with
        // BelowMinimumShelfLife when policy blocks, whether or not the sweep has run.
        SeedPolicy(minimumShelfLifeDays: 30);
        var lot = SeedLot(29);

        var suggestion = await new PickLotSuggestionService(_fixture.DbContext, _clock)
            .SuggestAsync(_itemId, _warehouseId, requestedQuantity: 10m, cancellationToken: CancellationToken.None);

        Assert.Equal(30, suggestion.MinimumShelfLifeDays);
        Assert.True(suggestion.BlockBelowMinimumShelfLife);

        var refused = Assert.Single(suggestion.Ineligible);

        Assert.Equal(lot.Id, refused.StockLotId);
        Assert.Equal(LotIneligibilityReason.BelowMinimumShelfLife, refused.Reason);
        Assert.Empty(suggestion.Lots);
    }

    public void Dispose() => _fixture.Dispose();
}
