using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Routing;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Per-weekday opening hours on their own (spec §4; HIS-091). A single pair of times for the whole
/// week could not say "closed on Friday", which is the thing every hospital needs to say.
/// </summary>
public class PharmacyLocationHoursTests
{
    private static PharmacyLocation Location() =>
        PharmacyLocation.Create("SAT", "Satellite", PharmacyServiceType.Inpatient, Guid.NewGuid());

    [Fact]
    public void ADayWithNoRow_IsClosed_NotUnknown()
    {
        var location = Location();

        location.SetWeeklyHours([
            PharmacyLocationHours.Create(location.Id, DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0)),
        ]);

        // Monday inside the window.
        Assert.True(location.IsOpenAt(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero)));

        // Monday outside it.
        Assert.False(location.IsOpenAt(new DateTimeOffset(2026, 6, 1, 17, 0, 0, TimeSpan.Zero)));

        // Tuesday: no row at all. Routing has to decide, and a maybe is not a decision.
        Assert.False(location.IsOpenAt(new DateTimeOffset(2026, 6, 2, 9, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void AShiftThatCrossesMidnight_CoversBothEnds()
    {
        var hours = PharmacyLocationHours.Create(Guid.NewGuid(), DayOfWeek.Friday, new TimeOnly(22, 0), new TimeOnly(6, 0));

        Assert.True(hours.CrossesMidnight);
        Assert.True(hours.Covers(new TimeOnly(23, 30)));
        Assert.True(hours.Covers(new TimeOnly(2, 0)));
        Assert.False(hours.Covers(new TimeOnly(12, 0)));

        // And the location reads it as still open after midnight, on the following day.
        var location = Location();
        location.SetWeeklyHours([PharmacyLocationHours.Create(location.Id, DayOfWeek.Friday, new TimeOnly(22, 0), new TimeOnly(6, 0))]);

        // 2026-06-05 is a Friday; 02:00 on the Saturday is still that Friday shift.
        Assert.True(location.IsOpenAt(new DateTimeOffset(2026, 6, 5, 23, 0, 0, TimeSpan.Zero)));
        Assert.True(location.IsOpenAt(new DateTimeOffset(2026, 6, 6, 2, 0, 0, TimeSpan.Zero)));
        Assert.False(location.IsOpenAt(new DateTimeOffset(2026, 6, 6, 8, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void WithNoWeeklyRows_ALocationBehavesExactlyAsItDidBeforeThisExisted()
    {
        var location = PharmacyLocation.Create(
            "MAIN", "Main", PharmacyServiceType.Inpatient, Guid.NewGuid(),
            opensAt: new TimeOnly(8, 0), closesAt: new TimeOnly(20, 0));

        Assert.True(location.IsOpenAt(new DateTimeOffset(2026, 6, 2, 9, 0, 0, TimeSpan.Zero)));
        Assert.False(location.IsOpenAt(new DateTimeOffset(2026, 6, 2, 21, 0, 0, TimeSpan.Zero)));

        var alwaysOpen = PharmacyLocation.Create(
            "24H", "Round the clock", PharmacyServiceType.Inpatient, Guid.NewGuid(), operatesAroundTheClock: true);

        Assert.True(alwaysOpen.IsOpenAt(new DateTimeOffset(2026, 6, 2, 3, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void ALocationIsNotItsOwnFallback()
    {
        var location = Location();

        Assert.Throws<ArgumentException>(() => location.SetAfterHoursFallback(location.Id));
    }
}

/// <summary>
/// The routing engine, the after-hours record and the STAT lane (spec §4, §14; HIS-091).
/// </summary>
public class PharmacyRoutingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    // A Monday morning, inside the satellite's hours; and a Monday night, outside them.
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private PharmacyRoutingService Routing() => new(_fixture.DbContext);

    [Fact]
    public async Task ARuleRoutesByMedicationClass_AndTheReasonSaysWhichRule()
    {
        var world = await BuildAsync();

        // Rule 10 sends cytotoxics to the theatre satellite; rule 90 is the catch-all.
        await AddRuleAsync(10, "Cytotoxics to theatre", world.SatelliteId, medicationClass: RoutedMedicationClass.Hazardous);
        await AddRuleAsync(90, "Everything else to the main pharmacy", world.MainId);

        var hazardous = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Routine, [RoutedMedicationClass.Hazardous], null, null),
            _clock.UtcNow, CancellationToken.None);

        Assert.Equal(world.SatelliteId, hazardous.PharmacyLocationId);
        Assert.Contains("Cytotoxics to theatre", hazardous.Reason);
        Assert.False(hazardous.WasAfterHoursFallback);

        var ordinary = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Routine, [], null, null),
            _clock.UtcNow, CancellationToken.None);

        Assert.Equal(world.MainId, ordinary.PharmacyLocationId);
        Assert.Contains("Everything else", ordinary.Reason);
    }

    [Fact]
    public async Task ARuleWhoseTargetCannotHoldTheClass_IsSkippedRatherThanObeyed()
    {
        var world = await BuildAsync();

        // The main pharmacy does not allow controlled drugs in this world; a rule that sends them
        // there is a mistake in the rules, and the engine moves on rather than acting on it.
        await AddRuleAsync(10, "Controlled to main", world.MainId, medicationClass: RoutedMedicationClass.Controlled);
        await AddRuleAsync(20, "Controlled to the cupboard", world.ControlledStoreId, medicationClass: RoutedMedicationClass.Controlled);

        var outcome = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Routine, [RoutedMedicationClass.Controlled], null, null),
            _clock.UtcNow, CancellationToken.None);

        Assert.Equal(world.ControlledStoreId, outcome.PharmacyLocationId);
    }

    [Fact]
    public async Task SavingARuleForAClassItsTargetCannotHold_IsRefused()
    {
        var world = await BuildAsync();
        var handler = new SaveRoutingRuleCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var dead = await handler.Handle(
            new SaveRoutingRuleCommand(10, "Controlled to main", world.MainId, MedicationClass: RoutedMedicationClass.Controlled),
            CancellationToken.None);
        Assert.True(dead.IsFailure);
        Assert.Equal("RoutingRule.TargetCannotHoldClass", dead.FirstError.Code);

        var live = await handler.Handle(
            new SaveRoutingRuleCommand(20, "Controlled to the cupboard", world.ControlledStoreId, MedicationClass: RoutedMedicationClass.Controlled),
            CancellationToken.None);
        Assert.True(live.IsSuccess, live.IsFailure ? live.FirstError.Message : null);
    }

    [Fact]
    public async Task ReroutingSendsALiveOrderThroughTheRules_ButNeverMovesAClosedOne()
    {
        var world = await BuildAsync();
        await AddRuleAsync(10, "Everything to the satellite", world.SatelliteId);
        var live = await AddOrderAsync(world, OrderPriority.Routine, PharmacyOrderStatus.Received);
        var cancelled = await AddOrderAsync(world, OrderPriority.Routine, PharmacyOrderStatus.Cancelled);
        var handler = new RerouteOrderCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, Routing(), _clock);

        var moved = await handler.Handle(new RerouteOrderCommand(live), CancellationToken.None);
        Assert.True(moved.IsSuccess, moved.IsFailure ? moved.FirstError.Message : null);
        Assert.Equal(world.SatelliteId, moved.Value.PharmacyLocationId);

        var refused = await handler.Handle(new RerouteOrderCommand(cancelled), CancellationToken.None);
        Assert.Equal("PharmacyOrder.Closed", refused.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        var orders = await _fixture.DbContext.PharmacyOrders.AsNoTracking().ToDictionaryAsync(o => o.Id);
        Assert.Equal(world.SatelliteId, orders[live].PharmacyLocationId);
        Assert.Equal(world.MainId, orders[cancelled].PharmacyLocationId);
    }

    [Fact]
    public async Task WhenTheTargetIsClosed_ItsFallbackTakesTheOrder_AndTheReasonSaysSo()
    {
        var world = await BuildAsync();

        await AddRuleAsync(10, "Inpatient to the satellite", world.SatelliteId, encounterType: EncounterType.Inpatient);

        // 09:00 on a Monday: the satellite is open and keeps its own orders.
        var inHours = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Routine, [], null, null),
            _clock.UtcNow, CancellationToken.None);

        Assert.Equal(world.SatelliteId, inHours.PharmacyLocationId);
        Assert.False(inHours.WasAfterHoursFallback);

        // 23:00: closed. The main pharmacy is its fallback and runs around the clock.
        var afterHours = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Routine, [], null, null),
            new DateTimeOffset(2026, 6, 1, 23, 0, 0, TimeSpan.Zero), CancellationToken.None);

        Assert.Equal(world.MainId, afterHours.PharmacyLocationId);
        Assert.True(afterHours.WasAfterHoursFallback);
        Assert.Contains("closed", afterHours.Reason);
    }

    [Fact]
    public async Task AClosedTargetWithNoFallback_FallsToTheNextRule_NotToALockedDoor()
    {
        var world = await BuildAsync();

        // The controlled store closes at night and has no fallback configured.
        await AddRuleAsync(10, "Controlled to the cupboard", world.ControlledStoreId);
        await AddRuleAsync(20, "Anything still unrouted to main", world.MainId);

        var outcome = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Routine, [], null, null),
            new DateTimeOffset(2026, 6, 1, 23, 0, 0, TimeSpan.Zero), CancellationToken.None);

        Assert.Equal(world.MainId, outcome.PharmacyLocationId);
        Assert.False(outcome.WasAfterHoursFallback);
    }

    [Fact]
    public async Task WithNoRules_NothingIsRouted_AndTheOrderSaysWhy()
    {
        await BuildAsync();

        var outcome = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Routine, [], null, null),
            _clock.UtcNow, CancellationToken.None);

        Assert.Null(outcome.PharmacyLocationId);
        Assert.Equal(PharmacyRoutingService.NoRuleMatched, outcome.Reason);
    }

    [Fact]
    public async Task APriorityRuleCanSendStatSomewhereElse_AndFirstMatchWins()
    {
        var world = await BuildAsync();

        await AddRuleAsync(10, "STAT to the main pharmacy", world.MainId, priority: OrderPriority.Stat);
        await AddRuleAsync(20, "Inpatient to the satellite", world.SatelliteId, encounterType: EncounterType.Inpatient);

        var stat = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Stat, [], null, null),
            _clock.UtcNow, CancellationToken.None);

        Assert.Equal(world.MainId, stat.PharmacyLocationId);

        var routine = await Routing().RouteAsync(
            new RoutingRequest(EncounterType.Inpatient, OrderPriority.Routine, [], null, null),
            _clock.UtcNow, CancellationToken.None);

        Assert.Equal(world.SatelliteId, routine.PharmacyLocationId);
    }

    // ---- After hours ---------------------------------------------------------------------------

    [Fact]
    public async Task AnActionWhileTheLocationIsClosed_IsRecorded_AndOneWhileItIsOpenIsNot()
    {
        var world = await BuildAsync();

        var openHours = await AfterHoursStamp.RecordIfClosedAsync(
            _fixture.DbContext, world.SatelliteId, AfterHoursAction.Verification, _currentUser.UserId!.Value,
            _clock.UtcNow, CancellationToken.None);

        Assert.Null(openHours);

        var night = new DateTimeOffset(2026, 6, 1, 23, 0, 0, TimeSpan.Zero);

        var stamped = await AfterHoursStamp.RecordIfClosedAsync(
            _fixture.DbContext, world.SatelliteId, AfterHoursAction.Verification, _currentUser.UserId!.Value,
            night, CancellationToken.None, patientId: world.PatientId);

        Assert.NotNull(stamped);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var recorded = await _fixture.DbContext.AfterHoursEvents.SingleAsync();
        Assert.Equal(world.SatelliteId, recorded.PharmacyLocationId);
        Assert.Equal(AfterHoursAction.Verification, recorded.Action);
        Assert.Equal(night, recorded.OccurredAt);

        // The record explains itself later: what the hours actually said at the time.
        Assert.Contains("Mon", recorded.HoursSummary);

        var report = await new AfterHoursReportQueryHandler(_fixture.DbContext, new MutableDateTimeProvider(night.AddHours(1)))
            .Handle(new AfterHoursReportQuery(), CancellationToken.None);

        Assert.True(report.IsSuccess);
        Assert.Single(report.Value);
    }

    [Fact]
    public async Task ALocationThatDemandsAReason_OnlyDemandsItWhileItIsClosed()
    {
        var world = await BuildAsync();

        var satellite = await _fixture.DbContext.PharmacyLocations.SingleAsync(l => l.Id == world.SatelliteId);
        satellite.SetRequiresAfterHoursOverrideReason(true);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.False(await AfterHoursStamp.RequiresReasonAsync(
            _fixture.DbContext, world.SatelliteId, _clock.UtcNow, CancellationToken.None));

        Assert.True(await AfterHoursStamp.RequiresReasonAsync(
            _fixture.DbContext, world.SatelliteId, new DateTimeOffset(2026, 6, 1, 23, 0, 0, TimeSpan.Zero), CancellationToken.None));

        // A round-the-clock pharmacy has no out-of-hours to ask about.
        Assert.False(await AfterHoursStamp.RequiresReasonAsync(
            _fixture.DbContext, world.MainId, new DateTimeOffset(2026, 6, 1, 23, 0, 0, TimeSpan.Zero), CancellationToken.None));
    }

    private sealed record World(Guid MainId, Guid SatelliteId, Guid ControlledStoreId, Guid PatientId, Guid EncounterId, Guid ConceptId);

    private async Task AddRuleAsync(
        int sequence,
        string name,
        Guid target,
        EncounterType? encounterType = null,
        OrderPriority? priority = null,
        RoutedMedicationClass medicationClass = RoutedMedicationClass.Any)
    {
        _fixture.DbContext.RoutingRules.Add(RoutingRule.Create(
            sequence, name, target, encounterType: encounterType, priority: priority, medicationClass: medicationClass));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> AddOrderAsync(World world, OrderPriority priority, PharmacyOrderStatus status)
    {
        var db = _fixture.DbContext;

        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, "Test medicine", "1 g", MedicationRoute.IV, "OD",
            new DateOnly(2026, 6, 1), _currentUser.UserId!.Value, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, "Test medicine 1 g", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow, world.ConceptId, priority: priority);

        order.AssignToLocation(world.MainId);

        if (status is PharmacyOrderStatus.ReadyForPreparation)
            order.MarkReadyForPreparation(_clock.UtcNow);

        if (status is PharmacyOrderStatus.Cancelled)
            order.Cancel(_clock.UtcNow);

        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return order.Id;
    }

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-1), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Store");
        var satelliteWarehouse = Warehouse.Create("PH-SAT", "Theatre Store");
        var controlledWarehouse = Warehouse.Create("PH-CD", "Controlled Store");
        db.Warehouses.AddRange(warehouse, satelliteWarehouse, controlledWarehouse);
        await db.SaveChangesAsync();

        // The main pharmacy runs around the clock and holds nothing special.
        var main = PharmacyLocation.Create(
            "MAIN", "Main Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id, operatesAroundTheClock: true);

        // The theatre satellite works weekdays 08:00-16:00 and falls back to the main pharmacy.
        var satellite = PharmacyLocation.Create(
            "SAT", "Theatre Satellite", PharmacyServiceType.Inpatient, satelliteWarehouse.Id,
            allowsHazardous: true, allowsCompounding: true);

        // The controlled store keeps the same hours and has no fallback.
        var controlledStore = PharmacyLocation.Create(
            "CD", "Controlled Store", PharmacyServiceType.Inpatient, controlledWarehouse.Id,
            allowsControlledDrugs: true);

        db.PharmacyLocations.AddRange(main, satellite, controlledStore);
        await db.SaveChangesAsync();

        foreach (var location in new[] { satellite, controlledStore })
        {
            var week = Enumerable
                .Range(0, 5)
                .Select(d => PharmacyLocationHours.Create(location.Id, (DayOfWeek)(d + 1), new TimeOnly(8, 0), new TimeOnly(16, 0)))
                .ToList();

            location.SetWeeklyHours(week);

            // Added to the set explicitly: a child whose Id is assigned in the entity and handed to
            // an already-tracked parent is inferred Modified, and its insert becomes an UPDATE
            // against a row that is not there. Same trap as the kit assembler and the floor-stock
            // list editor.
            db.PharmacyLocationHours.AddRange(week);
        }

        satellite.SetAfterHoursFallback(main.Id);
        await db.SaveChangesAsync();

        var concept = MedicationConcept.Create("TEST-1", "Test medicine", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(main.Id, satellite.Id, controlledStore.Id, patient.Id, encounter.Id, concept.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
