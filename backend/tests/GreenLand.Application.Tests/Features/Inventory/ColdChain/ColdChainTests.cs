using GreenLand.Application.Features.Inventory.ColdChain;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.ColdChain;

/// <summary>
/// Covers the thing cold-chain monitoring is for (spec §27): an excursion is an interval with a
/// duration and a peak, not a pile of individual readings, and whether the stock survived it is a
/// judgement someone records rather than something the system infers.
/// </summary>
public class ColdChainTests : IDisposable
{
    // Postgres, not SQLite: the status board orders readings by ReadingAt in SQL, a DateTimeOffset the
    // SQLite provider refuses to order by (HIS-036 / HIS-044).
    private readonly PostgresFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    private readonly Guid _warehouseId;
    private readonly Guid _fridgeId;
    private readonly Guid _unmonitoredShelfId;

    public ColdChainTests()
    {
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        // A vaccine fridge: 2–8 °C is the standard range.
        var fridge = WarehouseLocation.Create(
            warehouse.Id, "FRIDGE-1", "Vaccine Fridge 1",
            minTemperatureCelsius: 2m, maxTemperatureCelsius: 8m);

        var shelf = WarehouseLocation.Create(warehouse.Id, "SHELF-1", "Dry Shelf 1");

        _fixture.DbContext.WarehouseLocations.AddRange(fridge, shelf);
        _fixture.DbContext.SaveChanges();

        _warehouseId = warehouse.Id;
        _fridgeId = fridge.Id;
        _unmonitoredShelfId = shelf.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordTemperatureReadingCommandHandler RecordHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, _fixture.DocumentNumberGenerator,
            new FakeCurrentUserService { UserId = Guid.NewGuid() });

    private ReviewTemperatureExcursionCommandHandler ReviewHandler(Guid? userId = null) =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock,
            new FakeCurrentUserService { UserId = userId ?? Guid.NewGuid() });

    private async Task ReadAsync(decimal celsius, DateTimeOffset at, Guid? locationId = null)
    {
        var result = await RecordHandler().Handle(
            new RecordTemperatureReadingCommand(_warehouseId, celsius, locationId ?? _fridgeId, at),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private static DateTimeOffset At(int hour) => new(2026, 8, 28, hour, 0, 0, TimeSpan.Zero);

    [RequiresPostgresFact]
    public async Task AnInRangeReading_OpensNoExcursion()
    {
        await ReadAsync(5m, At(9));

        Assert.Empty(await _fixture.DbContext.TemperatureExcursions.AsNoTracking().ToListAsync());

        var reading = await _fixture.DbContext.TemperatureReadings.AsNoTracking().SingleAsync();
        Assert.False(reading.IsExcursion);
        Assert.Equal(0m, reading.DeviationCelsius);
    }

    [RequiresPostgresFact]
    public async Task AnOutOfRangeReading_OpensAnExcursion()
    {
        await ReadAsync(12m, At(9));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();
        Assert.Equal(ExcursionStatus.Open, excursion.Status);
        Assert.Equal(12m, excursion.PeakTemperatureCelsius);
        Assert.True(excursion.IsOngoing);
    }

    [RequiresPostgresFact]
    public async Task FurtherOutOfRangeReadings_ExtendTheSameExcursionRatherThanOpeningMore()
    {
        // A six-hour fridge failure is one event, not four.
        await ReadAsync(10m, At(9));
        await ReadAsync(12m, At(11));
        await ReadAsync(11m, At(13));
        await ReadAsync(14m, At(15));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();
        Assert.Equal(4, excursion.ReadingCount);
        Assert.Equal(14m, excursion.PeakTemperatureCelsius);
        Assert.Equal(360, excursion.DurationMinutes);
    }

    [RequiresPostgresFact]
    public async Task ThePeakIsTheWorstReadingNotTheLatest()
    {
        await ReadAsync(14m, At(9));
        await ReadAsync(10m, At(11));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();
        Assert.Equal(14m, excursion.PeakTemperatureCelsius);
    }

    [RequiresPostgresFact]
    public async Task ForATooColdExcursion_ThePeakIsTheLowestReading()
    {
        await ReadAsync(1m, At(9));
        await ReadAsync(-3m, At(10));
        await ReadAsync(0m, At(11));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();
        Assert.Equal(-3m, excursion.PeakTemperatureCelsius);
    }

    [RequiresPostgresFact]
    public async Task AnInRangeReading_EndsTheExcursionButLeavesItToBeReviewed()
    {
        await ReadAsync(12m, At(9));
        await ReadAsync(5m, At(12));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();
        Assert.Equal(ExcursionStatus.UnderReview, excursion.Status);
        Assert.False(excursion.IsOngoing);
        Assert.Equal(180, excursion.DurationMinutes);
    }

    [RequiresPostgresFact]
    public async Task AfterRecovery_AFurtherFailureOpensANewExcursion()
    {
        await ReadAsync(12m, At(9));
        await ReadAsync(5m, At(12));
        await ReadAsync(11m, At(15));

        var excursions = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().ToListAsync();
        Assert.Equal(2, excursions.Count);
    }

    [RequiresPostgresFact]
    public async Task ExcursionsAreTrackedPerLocation()
    {
        var secondFridge = WarehouseLocation.Create(
            _warehouseId, "FRIDGE-2", "Vaccine Fridge 2", minTemperatureCelsius: 2m, maxTemperatureCelsius: 8m);
        _fixture.DbContext.WarehouseLocations.Add(secondFridge);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await ReadAsync(12m, At(9));
        await ReadAsync(13m, At(9), secondFridge.Id);

        var excursions = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().ToListAsync();
        Assert.Equal(2, excursions.Count);
    }

    [RequiresPostgresFact]
    public async Task ALocationWithNoDeclaredRange_NeverRaisesAnExcursion()
    {
        // A dry shelf has no temperature requirement; a hot day is not an incident.
        await ReadAsync(31m, At(9), _unmonitoredShelfId);

        Assert.Empty(await _fixture.DbContext.TemperatureExcursions.AsNoTracking().ToListAsync());
    }

    [RequiresPostgresFact]
    public async Task TheAllowedRangeIsFrozenOntoTheReading()
    {
        await ReadAsync(12m, At(9));

        var reading = await _fixture.DbContext.TemperatureReadings.AsNoTracking().SingleAsync();
        Assert.Equal(2m, reading.MinAllowedCelsius);
        Assert.Equal(8m, reading.MaxAllowedCelsius);
        Assert.Equal(4m, reading.DeviationCelsius);
    }

    [RequiresPostgresFact]
    public async Task WideningTheRangeAfterwards_DoesNotRewriteHistory()
    {
        await ReadAsync(12m, At(9));

        var fridge = await _fixture.DbContext.WarehouseLocations.SingleAsync(l => l.Id == _fridgeId);
        fridge.Update(fridge.Name, fridge.ArabicName, fridge.LocationType, fridge.Level,
            fridge.Capacity, fridge.AllowedCategoryId, minTemperatureCelsius: 2m, maxTemperatureCelsius: 25m,
            securityClass: fridge.SecurityClass);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // It was an excursion when it happened, and it stays one.
        var reading = await _fixture.DbContext.TemperatureReadings.AsNoTracking().SingleAsync();
        Assert.True(reading.IsExcursion);
        Assert.Equal(8m, reading.MaxAllowedCelsius);
    }

    [RequiresPostgresFact]
    public async Task Review_IsRefusedWhileTheLocationIsStillOutOfRange()
    {
        await ReadAsync(12m, At(9));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();

        var result = await ReviewHandler().Handle(
            new ReviewTemperatureExcursionCommand(excursion.Id, true, "Looks fine."), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ColdChain.StillOutOfRange", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Review_RequiresItsReasoning()
    {
        await ReadAsync(12m, At(9));
        await ReadAsync(5m, At(11));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();

        var result = await ReviewHandler().Handle(
            new ReviewTemperatureExcursionCommand(excursion.Id, true, "   "), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ColdChain.InvalidReview", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Review_RecordsTheVerdictWhoMadeItAndWhy()
    {
        await ReadAsync(12m, At(9));
        await ReadAsync(5m, At(11));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();
        var pharmacistId = Guid.NewGuid();

        Assert.True((await ReviewHandler(pharmacistId).Handle(
            new ReviewTemperatureExcursionCommand(
                excursion.Id, false,
                "Peak 12 °C for two hours exceeds the manufacturer's cumulative excursion allowance for this vaccine."),
            CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var reviewed = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();
        Assert.Equal(ExcursionStatus.ResolvedStockCompromised, reviewed.Status);
        Assert.Equal(pharmacistId, reviewed.ReviewedByUserId);
        Assert.Contains("manufacturer", reviewed.ReviewNotes);
    }

    [RequiresPostgresFact]
    public async Task Review_CannotBeDoneTwice()
    {
        await ReadAsync(12m, At(9));
        await ReadAsync(5m, At(11));

        var excursion = await _fixture.DbContext.TemperatureExcursions.AsNoTracking().SingleAsync();

        await ReviewHandler().Handle(
            new ReviewTemperatureExcursionCommand(excursion.Id, true, "Within allowance."), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await ReviewHandler().Handle(
            new ReviewTemperatureExcursionCommand(excursion.Id, false, "Changed my mind."), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ColdChain.CannotReview", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Record_RefusesAReadingOutsideAnyPlausibleRange()
    {
        var result = await RecordHandler().Handle(
            new RecordTemperatureReadingCommand(_warehouseId, 450m, _fridgeId, At(9)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ColdChain.InvalidReading", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Record_RefusesALocationBelongingToAnotherWarehouse()
    {
        var otherWarehouse = Warehouse.Create("WH2", "Warehouse Two");
        _fixture.DbContext.Warehouses.Add(otherWarehouse);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecordHandler().Handle(
            new RecordTemperatureReadingCommand(otherWarehouse.Id, 5m, _fridgeId, At(9)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ColdChain.LocationMismatch", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task Status_FlagsALocationNobodyHasEverRead()
    {
        // Silence looks identical to health unless it is called out.
        var result = await new GetColdChainStatusQueryHandler(_fixture.DbContext)
            .Handle(new GetColdChainStatusQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var fridge = Assert.Single(result.Value);
        Assert.True(fridge.HasNeverBeenRead);
        Assert.Null(fridge.LatestTemperatureCelsius);
    }

    [RequiresPostgresFact]
    public async Task Status_ReportsTheLatestReadingAndWhetherItIsOutOfRange()
    {
        await ReadAsync(5m, At(9));
        await ReadAsync(12m, At(11));

        var result = await new GetColdChainStatusQueryHandler(_fixture.DbContext)
            .Handle(new GetColdChainStatusQuery(), CancellationToken.None);

        var fridge = Assert.Single(result.Value);
        Assert.Equal(12m, fridge.LatestTemperatureCelsius);
        Assert.True(fridge.IsCurrentlyOutOfRange);
        Assert.NotNull(fridge.OngoingExcursionId);
        Assert.False(fridge.HasNeverBeenRead);
    }

    [RequiresPostgresFact]
    public async Task Status_ExcludesLocationsWithNoTemperatureRequirement()
    {
        // The dry shelf declares no range, so it is not a cold-chain location at all.
        var result = await new GetColdChainStatusQueryHandler(_fixture.DbContext)
            .Handle(new GetColdChainStatusQuery(), CancellationToken.None);

        Assert.DoesNotContain(result.Value, s => s.LocationId == _unmonitoredShelfId);
    }

    [RequiresPostgresFact]
    public async Task ListExcursions_PutsOngoingOnesFirst()
    {
        // An older failure that has been resolved, then a current one.
        await ReadAsync(12m, At(6));
        await ReadAsync(5m, At(7));
        await ReadAsync(13m, At(15));

        var result = await new ListTemperatureExcursionsQueryHandler(_fixture.DbContext)
            .Handle(new ListTemperatureExcursionsQuery(), CancellationToken.None);

        Assert.Equal(2, result.Value.Count);
        Assert.True(result.Value[0].IsOngoing);
    }

    [RequiresPostgresFact]
    public async Task ListReadings_CanBeNarrowedToExcursionsOnly()
    {
        await ReadAsync(5m, At(9));
        await ReadAsync(12m, At(11));
        await ReadAsync(6m, At(13));

        var result = await new ListTemperatureReadingsQueryHandler(_fixture.DbContext)
            .Handle(new ListTemperatureReadingsQuery(ExcursionsOnly: true), CancellationToken.None);

        var reading = Assert.Single(result.Value);
        Assert.Equal(12m, reading.TemperatureCelsius);
    }

    public void Dispose() => _fixture.Dispose();
}
