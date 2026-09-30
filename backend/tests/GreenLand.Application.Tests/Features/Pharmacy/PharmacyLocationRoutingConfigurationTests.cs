using GreenLand.Application.Features.Pharmacy.Locations;
using GreenLand.Application.Features.Pharmacy.Routing;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// After-hours routing can be switched on through the location command surface (HIS-198).
///
/// <para>
/// <b>What was unreachable.</b> <c>SetAfterHoursFallback</c>, <c>SetRequiresAfterHoursOverrideReason</c>,
/// <c>SetWeeklyHours</c> and <c>SetSupplyingWarehouse</c> were called only from <c>tests/</c>, and every
/// property behind them is private-set. <c>PharmacyRoutingService</c> reads all four **in production**: a
/// <c>Where(l =&gt; l.AfterHoursFallbackLocationId is not null)</c> whose result was always empty, four
/// <c>Include(l =&gt; l.Hours)</c> over an always-empty collection, a fallback branch never taken, and an
/// override-reason flag always false. The entity's own comment is the indictment — <i>"an order queued at a
/// locked door at 3 a.m. is worse than one nobody routed."</i>
/// </para>
///
/// <para>
/// <b>What is not claimed:</b> nothing in <c>PharmacyRoutingService</c> changed. It was correct; it was
/// reading configuration that could not exist.
/// </para>
/// </summary>
public class PharmacyLocationRoutingConfigurationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static readonly DateTimeOffset MondayEvening = new(2026, 6, 1, 23, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset MondayMorning = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private SavePharmacyLocationCommandHandler SaveHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private Guid _warehouseId;
    private Guid _otherWarehouseId;

    public PharmacyLocationRoutingConfigurationTests()
    {
        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        var other = Warehouse.Create("CENTRAL", "Central Store");
        _fixture.DbContext.Warehouses.AddRange(warehouse, other);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _warehouseId = warehouse.Id;
        _otherWarehouseId = other.Id;
    }

    private SavePharmacyLocationCommand Command(
        string code,
        Guid? id = null,
        bool operatesAroundTheClock = false,
        TimeOnly? opensAt = null,
        TimeOnly? closesAt = null,
        Guid? afterHoursFallbackLocationId = null,
        bool? requiresAfterHoursOverrideReason = null,
        Guid? supplyingWarehouseId = null,
        IReadOnlyList<PharmacyLocationHoursInput>? weeklyHours = null) =>
        new(
            Id: id,
            Code: code,
            NameEn: code + " pharmacy",
            NameAr: null,
            ServiceType: PharmacyServiceType.Outpatient,
            WarehouseId: _warehouseId,
            WarehouseLocationId: null,
            ResponsiblePharmacistUserId: null,
            OperatesAroundTheClock: operatesAroundTheClock,
            OpensAt: opensAt,
            ClosesAt: closesAt,
            AllowsControlledDrugs: true,
            AllowsHazardous: true,
            AllowsCompounding: true,
            FulfillmentPriority: 100,
            ReservesAllVerifiedOrders: false,
            AfterHoursFallbackLocationId: afterHoursFallbackLocationId,
            RequiresAfterHoursOverrideReason: requiresAfterHoursOverrideReason,
            SupplyingWarehouseId: supplyingWarehouseId,
            WeeklyHours: weeklyHours);

    private async Task<Guid> SaveAsync(SavePharmacyLocationCommand command)
    {
        var result = await SaveHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    // ---- Acceptance 1: the fallback ---------------------------------------------------------------

    [Fact]
    public async Task ALocationSavedWithAFallback_ReadsItBack()
    {
        var mainId = await SaveAsync(Command("MAIN", operatesAroundTheClock: true));
        var satelliteId = await SaveAsync(Command("SAT", afterHoursFallbackLocationId: mainId));

        var stored = _fixture.DbContext.PharmacyLocations.Single(l => l.Id == satelliteId);

        Assert.Equal(mainId, stored.AfterHoursFallbackLocationId);

        // Read back off the entity rather than through ListPharmacyLocationsQuery: that query does not
        // translate at all (its warehouse join boxes both keys to object), which this file was the first
        // thing ever to execute and which is a pre-existing defect outside this task. See the LOG.
    }

    [Fact]
    public async Task RoutingSendsAClosedLocationsOrderToItsFallback()
    {
        // The branch that could never be taken. Before this task the fallback could not be set, so a
        // closed target fell through to "no rule matched" and the order queued at a locked door.
        var mainId = await SaveAsync(Command("MAIN", operatesAroundTheClock: true));
        var satelliteId = await SaveAsync(Command(
            "SAT",
            weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0))],
            afterHoursFallbackLocationId: mainId));

        _fixture.DbContext.RoutingRules.Add(RoutingRule.Create(1, "Outpatient to satellite", satelliteId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var service = new PharmacyRoutingService(_fixture.DbContext);
        var request = new RoutingRequest(null, OrderPriority.Routine, [], null, null);

        var openHours = await service.RouteAsync(request, MondayMorning, CancellationToken.None);
        Assert.Equal(satelliteId, openHours.PharmacyLocationId);
        Assert.False(openHours.WasAfterHoursFallback);

        var afterHours = await service.RouteAsync(request, MondayEvening, CancellationToken.None);
        Assert.Equal(mainId, afterHours.PharmacyLocationId);
        Assert.True(afterHours.WasAfterHoursFallback);
    }

    // ---- Acceptance 2: weekly hours beat OpensAt/ClosesAt -----------------------------------------

    [Fact]
    public async Task WeeklyHoursDecideOpenOrClosed_InPreferenceToOpensAtAndClosesAt()
    {
        // Saved with a round-the-clock-looking 00:00-23:59 window AND a Monday 08:00-16:00 week. The
        // entity says a location with any weekday row is governed by those rows alone, so Monday evening
        // is closed despite the wide OpensAt/ClosesAt.
        var id = await SaveAsync(Command(
            "SAT",
            opensAt: new TimeOnly(0, 0),
            closesAt: new TimeOnly(23, 59),
            weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0))]));

        var stored = await _fixture.DbContext.PharmacyLocations
            .Include(l => l.Hours)
            .SingleAsync(l => l.Id == id);

        Assert.True(stored.IsOpenAt(MondayMorning));
        Assert.False(stored.IsOpenAt(MondayEvening));

        // And the wide window is genuinely still stored, so this is the precedence rule firing rather
        // than the times having been dropped.
        Assert.Equal(new TimeOnly(0, 0), stored.OpensAt);
        Assert.True(stored.IsOpenAt(new TimeOnly(23, 0)));
    }

    [Fact]
    public async Task ADayWithNoWindow_IsClosed()
    {
        var id = await SaveAsync(Command(
            "SAT",
            weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0))]));

        var stored = await _fixture.DbContext.PharmacyLocations.Include(l => l.Hours).SingleAsync(l => l.Id == id);

        // Tuesday morning: same time of day, no row for that weekday.
        Assert.False(stored.IsOpenAt(MondayMorning.AddDays(1)));
    }

    [Fact]
    public async Task ReplacingTheWeek_DoesNotCollideOnTheUniqueIndex()
    {
        // The trap this handler had to avoid: PharmacyLocationHours has a filtered unique index on
        // (PharmacyLocationId, Day) and soft-deletes, so replacing Monday's window with a different one
        // collides unless the delete is saved before the insert.
        var id = await SaveAsync(Command(
            "SAT", weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0))]));

        await SaveAsync(Command(
            "SAT", id: id,
            weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(18, 0))]));

        var stored = await _fixture.DbContext.PharmacyLocations.Include(l => l.Hours).SingleAsync(l => l.Id == id);
        var monday = Assert.Single(stored.Hours);

        Assert.Equal(new TimeOnly(10, 0), monday.OpensAt);
        Assert.True(stored.IsOpenAt(MondayEvening.AddHours(-6)));
    }

    // ---- The save contract ------------------------------------------------------------------------

    [Fact]
    public async Task SavingWithoutMentioningTheRoutingConfiguration_LeavesItAlone()
    {
        // The reason the four are nullable. This is a full-save command a form posts in its entirety, so
        // a caller that does not yet send them must not silently clear a configured fallback.
        var mainId = await SaveAsync(Command("MAIN", operatesAroundTheClock: true));
        var satelliteId = await SaveAsync(Command(
            "SAT",
            afterHoursFallbackLocationId: mainId,
            requiresAfterHoursOverrideReason: true,
            supplyingWarehouseId: _otherWarehouseId,
            weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0))]));

        await SaveAsync(Command("SAT", id: satelliteId));

        var stored = await _fixture.DbContext.PharmacyLocations.Include(l => l.Hours).SingleAsync(l => l.Id == satelliteId);

        Assert.Equal(mainId, stored.AfterHoursFallbackLocationId);
        Assert.True(stored.RequiresAfterHoursOverrideReason);
        Assert.Equal(_otherWarehouseId, stored.SupplyingWarehouseId);
        Assert.Single(stored.Hours);
    }

    [Fact]
    public async Task ClearingIsStillExpressible_ByTheDomainsOwnEmptyGuidConvention()
    {
        var mainId = await SaveAsync(Command("MAIN", operatesAroundTheClock: true));
        var satelliteId = await SaveAsync(Command(
            "SAT",
            afterHoursFallbackLocationId: mainId,
            supplyingWarehouseId: _otherWarehouseId,
            weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(16, 0))]));

        // SetAfterHoursFallback and SetSupplyingWarehouse both read Guid.Empty as "no value"; an empty
        // week clears the week.
        await SaveAsync(Command(
            "SAT", id: satelliteId,
            afterHoursFallbackLocationId: Guid.Empty,
            supplyingWarehouseId: Guid.Empty,
            weeklyHours: []));

        var stored = await _fixture.DbContext.PharmacyLocations.Include(l => l.Hours).SingleAsync(l => l.Id == satelliteId);

        Assert.Null(stored.AfterHoursFallbackLocationId);
        Assert.Null(stored.SupplyingWarehouseId);
        Assert.Empty(stored.Hours);
    }

    [Fact]
    public async Task ALocationCannotBeItsOwnFallback()
    {
        var id = await SaveAsync(Command("SAT"));

        var result = await SaveHandler().Handle(
            Command("SAT", id: id, afterHoursFallbackLocationId: id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PharmacyLocation.InvalidRequest", result.FirstError.Code);
        Assert.Contains("its own after-hours fallback", result.FirstError.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task APharmacyCannotRequisitionFromItsOwnStore()
    {
        var id = await SaveAsync(Command("SAT"));

        var result = await SaveHandler().Handle(
            Command("SAT", id: id, supplyingWarehouseId: _warehouseId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Contains("its own store", result.FirstError.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TwoWindowsForOneDay_AreRefusedByTheValidator()
    {
        var result = new SavePharmacyLocationCommandValidator().Validate(Command(
            "SAT",
            weeklyHours:
            [
                new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(12, 0)),
                new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(13, 0), new TimeOnly(17, 0)),
            ]));

        // The table allows one row per day at most, so the second would fail on the unique index. A
        // validation failure names the problem; a database error does not.
        Assert.False(result.IsValid);
    }

    [Fact]
    public void AWindowThatOpensAndClosesAtTheSameMinute_IsRefusedByTheValidator()
    {
        var result = new SavePharmacyLocationCommandValidator().Validate(Command(
            "SAT",
            weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(8, 0))]));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void AWindowThatSpansMidnight_IsAccepted()
    {
        // Not a mistake: 22:00-06:00 is a night shift, and the entity reads it as spanning midnight.
        var result = new SavePharmacyLocationCommandValidator().Validate(Command(
            "SAT",
            weeklyHours: [new PharmacyLocationHoursInput(DayOfWeek.Friday, new TimeOnly(22, 0), new TimeOnly(6, 0))]));

        Assert.True(result.IsValid);
    }

    public void Dispose() => _fixture.Dispose();
}
