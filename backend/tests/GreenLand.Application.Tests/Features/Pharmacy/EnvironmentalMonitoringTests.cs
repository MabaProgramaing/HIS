using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Compounding;
using GreenLand.Application.Features.Pharmacy.Environment;
using GreenLand.Application.Features.Pharmacy.Oncology;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Environmental monitoring for the IV room (spec §34; HIS-112): the readings, the release that is
/// refused without one, and the excursion that sweeps the batches its window covers.
/// </summary>
public class EnvironmentalMonitoringTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 6, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() =>
        new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private SaveFormulaCommandHandler SaveFormula() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private SaveFormulaVersionCommandHandler SaveVersion() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private FormulaVersionLifecycleHandler VersionLifecycle() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private CreateCompoundingOrderCommandHandler CreateOrder() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, _currentUser, _clock);

    private RecordPreparationCommandHandler RecordPreparation() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, Gateway(), _fixture.DocumentNumberGenerator, _currentUser, _clock, new NutritionSafetyEvaluator(_fixture.DbContext));

    private PreparationLifecycleHandler PreparationLifecycle() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, new EnvironmentalReleaseGate(_fixture.DbContext), new OncologyProtocolReleaseGate(_fixture.DbContext));

    private CleanRoomWorkAreaCommandHandler WorkAreas() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private RecordEnvironmentalReadingCommandHandler Readings() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock, _fixture.DocumentNumberGenerator);

    private RecordEnvironmentalExcursionDecisionCommandHandler Decisions() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    // ---- The release gate ------------------------------------------------------------------------

    [Fact]
    public async Task Release_IsRefused_WhenNoReadingCoversTheMomentTheBatchWasCompounded()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);
        var preparationId = await CompoundAsync(world, areaId);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"CompoundedPreparation.{EnvironmentalReleaseRefusal.NoValidReading}", result.FirstError.Code);
        Assert.Contains("ISO5-A", result.FirstError.Message);

        _fixture.DbContext.ChangeTracker.Clear();

        var preparation = await _fixture.DbContext.CompoundedPreparations.AsNoTracking().FirstAsync(p => p.Id == preparationId);
        Assert.Equal(PreparationStatus.AwaitingCheck, preparation.Status);
    }

    [Fact]
    public async Task Release_IsAllowed_WhenAWithinLimitsReadingCoversTheBatch()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var preparationId = await CompoundAsync(world, areaId);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var preparation = await _fixture.DbContext.CompoundedPreparations.AsNoTracking().FirstAsync(p => p.Id == preparationId);
        Assert.Equal(PreparationStatus.Released, preparation.Status);
    }

    /// <summary>
    /// The permissive default. An area nobody has asked to gate behaves exactly as it did before
    /// monitoring existed -- switching this on is the facility's deliberate act, not something that
    /// stops the IV room the morning the feature ships.
    /// </summary>
    [Fact]
    public async Task Release_IsUntouched_WhenTheAreaDoesNotGate()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: false);
        var preparationId = await CompoundAsync(world, areaId);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    /// <summary>A batch made on an open bench has no monitored area, and is not condemned for it.</summary>
    [Fact]
    public async Task Release_IsUntouched_ForABatchWithNoWorkAreaAtAll()
    {
        var world = await BuildWorldAsync();
        await CreateAreaAsync(world, gates: true);

        var preparationId = await CompoundAsync(world, cleanRoomWorkAreaId: null);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Release_IsRefused_WhileAnExcursionCoveringTheBatchIsUndecided()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var preparationId = await CompoundAsync(world, areaId);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var breach = await RecordReadingAsync(areaId, temperature: 31m);

        Assert.False(breach.IsWithinLimits);
        Assert.NotNull(breach.OpenedExcursionId);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal($"CompoundedPreparation.{EnvironmentalReleaseRefusal.UndecidedExcursion}", result.FirstError.Code);
    }

    /// <summary>
    /// A released excursion is cover in its own right. Without this, a batch made before the area
    /// ever gave a within-limits reading would stay refused forever however the excursion was judged
    /// -- the gate would be overruling the pharmacist who had just looked at the numbers.
    /// </summary>
    [Fact]
    public async Task AReleasedExcursion_CoversTheBatchesItSwept_EvenWithNoEarlierGoodReading()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        // The very first reading this area ever gave was a bad one, so nothing good covers anything.
        var breach = await RecordReadingAsync(areaId, temperature: 31m);
        Assert.NotNull(breach.OpenedExcursionId);

        _clock.UtcNow = _clock.UtcNow.AddMinutes(30);
        var preparationId = await CompoundAsync(world, areaId);

        _clock.UtcNow = _clock.UtcNow.AddMinutes(30);
        await RecordReadingAsync(areaId, temperature: 20m);

        _currentUser.UserId = world.CheckerId;

        // Refused while nobody has judged it.
        var beforeDecision = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId), CancellationToken.None);

        Assert.True(beforeDecision.IsFailure);
        Assert.Equal($"CompoundedPreparation.{EnvironmentalReleaseRefusal.UndecidedExcursion}", beforeDecision.FirstError.Code);

        _fixture.DbContext.ChangeTracker.Clear();

        var decided = await Decisions().Handle(
            new RecordEnvironmentalExcursionDecisionCommand(
                breach.OpenedExcursionId!.Value, EnvironmentalExcursionDecision.Released, null, "Single spike; within action limits."),
            CancellationToken.None);

        Assert.True(decided.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var afterDecision = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId), CancellationToken.None);

        Assert.True(afterDecision.IsSuccess);
    }

    // ---- Readings and excursions -----------------------------------------------------------------

    /// <summary>
    /// The window starts at the last good reading, not at the bad one: the room was known to be in
    /// specification at 06:00 and known to be out of it at 09:00, so the batch made at 07:00 was made
    /// in conditions nobody can vouch for. Starting at the breach would quietly release it.
    /// </summary>
    [Fact]
    public async Task ABreach_OpensAnExcursionFromTheLastGoodReading_AndSweepsWhatWasMadeSince()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        var good = _clock.UtcNow;
        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var duringId = await CompoundAsync(world, areaId);

        _clock.UtcNow = _clock.UtcNow.AddHours(2);
        var breach = await RecordReadingAsync(areaId, temperature: 31m);

        Assert.NotNull(breach.OpenedExcursionId);
        Assert.Equal(1, breach.PreparationsSwept);

        _fixture.DbContext.ChangeTracker.Clear();

        var excursion = await _fixture.DbContext.EnvironmentalExcursions.AsNoTracking()
            .Include(e => e.Preparations)
            .FirstAsync(e => e.Id == breach.OpenedExcursionId);

        Assert.Equal(good, excursion.StartedAt);
        Assert.Null(excursion.EndedAt);
        Assert.Equal(EnvironmentalExcursionDecision.Pending, excursion.Decision);
        Assert.Equal(duringId, Assert.Single(excursion.Preparations).CompoundedPreparationId);
        Assert.Equal(PreparationStatus.AwaitingCheck, excursion.Preparations.First().StatusAtSweep);
    }

    /// <summary>
    /// The sweep runs again at closing, which is the whole reason it is idempotent: a batch compounded
    /// after the alarm and before the room recovered would be invisible to a one-shot sweep.
    /// </summary>
    [Fact]
    public async Task AGoodReading_ClosesTheExcursion_AndTheSweepCatchesWhatWasMadeAfterTheAlarm()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var beforeAlarmId = await CompoundAsync(world, areaId);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var breach = await RecordReadingAsync(areaId, temperature: 31m);
        Assert.Equal(1, breach.PreparationsSwept);

        // Somebody kept working while the room was out of specification.
        _clock.UtcNow = _clock.UtcNow.AddMinutes(30);
        var afterAlarmId = await CompoundAsync(world, areaId);

        _clock.UtcNow = _clock.UtcNow.AddMinutes(30);
        var recovered = await RecordReadingAsync(areaId, temperature: 20m);

        Assert.True(recovered.IsWithinLimits);
        Assert.Equal(breach.OpenedExcursionId, recovered.ClosedExcursionId);
        Assert.Equal(1, recovered.PreparationsSwept);

        _fixture.DbContext.ChangeTracker.Clear();

        var excursion = await _fixture.DbContext.EnvironmentalExcursions.AsNoTracking()
            .Include(e => e.Preparations)
            .FirstAsync(e => e.Id == breach.OpenedExcursionId);

        Assert.NotNull(excursion.EndedAt);
        Assert.Equal(
            new[] { beforeAlarmId, afterAlarmId }.OrderBy(x => x),
            excursion.Preparations.Select(p => p.CompoundedPreparationId).OrderBy(x => x));
    }

    [Fact]
    public async Task ASecondBreach_JoinsTheOpenExcursionRatherThanOpeningAnother()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var first = await RecordReadingAsync(areaId, temperature: 31m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var second = await RecordReadingAsync(areaId, temperature: 33m);

        Assert.NotNull(first.OpenedExcursionId);
        Assert.Null(second.OpenedExcursionId);
        Assert.Equal(first.ExcursionNumber, second.ExcursionNumber);

        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(1, await _fixture.DbContext.EnvironmentalExcursions.AsNoTracking()
            .CountAsync(e => e.CleanRoomWorkAreaId == areaId));
    }

    /// <summary>
    /// A room may monitor something it has not been given a specification for. Recording the number
    /// and inventing a limit for it are different things, and only the first is honest.
    /// </summary>
    [Fact]
    public async Task AParameterWithNoLimit_IsRecordedAndDoesNotJudgeTheReading()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        var outcome = await Readings().Handle(
            new RecordEnvironmentalReadingCommand(areaId, [
                new EnvironmentalReadingInput(EnvironmentalParameter.TemperatureCelsius, 20m),
                new EnvironmentalReadingInput(EnvironmentalParameter.AirChangesPerHour, 4m),
            ]),
            CancellationToken.None);

        Assert.True(outcome.IsSuccess);
        Assert.True(outcome.Value.IsWithinLimits);
        Assert.Null(outcome.Value.OpenedExcursionId);

        _fixture.DbContext.ChangeTracker.Clear();

        var reading = await _fixture.DbContext.EnvironmentalReadings.AsNoTracking()
            .Include(r => r.Values)
            .FirstAsync(r => r.Id == outcome.Value.ReadingId);

        Assert.Equal(2, reading.Values.Count);
        Assert.All(reading.Values, v => Assert.False(v.IsBreach));
    }

    // ---- Deciding --------------------------------------------------------------------------------

    [Fact]
    public async Task Quarantining_HoldsTheSweptBatches_AndSaysSoOnEachRow()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var preparationId = await CompoundAsync(world, areaId);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var breach = await RecordReadingAsync(areaId, temperature: 31m);

        _currentUser.UserId = world.CheckerId;

        var decided = await Decisions().Handle(
            new RecordEnvironmentalExcursionDecisionCommand(
                breach.OpenedExcursionId!.Value,
                EnvironmentalExcursionDecision.Quarantined,
                world.RejectionReasonId,
                "Particle count and temperature both out; hold everything made in the window."),
            CancellationToken.None);

        Assert.True(decided.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var preparation = await _fixture.DbContext.CompoundedPreparations.AsNoTracking().FirstAsync(p => p.Id == preparationId);
        Assert.Equal(PreparationStatus.Quarantined, preparation.Status);
        Assert.Equal(world.RejectionReasonId, preparation.RejectionReasonItemId);

        var excursion = await _fixture.DbContext.EnvironmentalExcursions.AsNoTracking()
            .Include(e => e.Preparations)
            .FirstAsync(e => e.Id == breach.OpenedExcursionId);

        Assert.Equal(EnvironmentalExcursionDecision.Quarantined, excursion.Decision);
        Assert.Equal(world.CheckerId, excursion.DecidedByUserId);
        Assert.True(Assert.Single(excursion.Preparations).WasQuarantined);
    }

    /// <summary>
    /// Releasing the excursion lifts the environmental hold. It does not release the batches: the
    /// independent second check is a different control, and belongs to a different pharmacist.
    /// </summary>
    [Fact]
    public async Task Releasing_LiftsTheHold_AndLeavesEachBatchToItsOwnCheck()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var preparationId = await CompoundAsync(world, areaId);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var breach = await RecordReadingAsync(areaId, temperature: 31m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        await RecordReadingAsync(areaId, temperature: 20m);

        _currentUser.UserId = world.CheckerId;

        var decided = await Decisions().Handle(
            new RecordEnvironmentalExcursionDecisionCommand(
                breach.OpenedExcursionId!.Value, EnvironmentalExcursionDecision.Released, null, "Within action limits on review."),
            CancellationToken.None);

        Assert.True(decided.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();

        var held = await _fixture.DbContext.CompoundedPreparations.AsNoTracking().FirstAsync(p => p.Id == preparationId);
        Assert.Equal(PreparationStatus.AwaitingCheck, held.Status);

        // And now the gate lets the release through, because nothing undecided covers it any more.
        var released = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId), CancellationToken.None);

        Assert.True(released.IsSuccess);
    }

    [Fact]
    public async Task ADecidedExcursion_CannotBeDecidedAgain()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var breach = await RecordReadingAsync(areaId, temperature: 31m);

        _currentUser.UserId = world.CheckerId;

        var first = await Decisions().Handle(
            new RecordEnvironmentalExcursionDecisionCommand(
                breach.OpenedExcursionId!.Value, EnvironmentalExcursionDecision.Released, null, "Reviewed."),
            CancellationToken.None);

        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await Decisions().Handle(
            new RecordEnvironmentalExcursionDecisionCommand(
                breach.OpenedExcursionId.Value, EnvironmentalExcursionDecision.Quarantined, world.RejectionReasonId, "Changed my mind."),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("EnvironmentalExcursion.AlreadyDecided", second.FirstError.Code);
    }

    // ---- Reading back ----------------------------------------------------------------------------

    [Fact]
    public async Task TheWorkAreaList_SaysWhenItWasLastReadAndWhetherItIsInExcursion()
    {
        var world = await BuildWorldAsync();
        var areaId = await CreateAreaAsync(world, gates: true);

        await RecordReadingAsync(areaId, temperature: 20m);

        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var breachAt = _clock.UtcNow;
        await RecordReadingAsync(areaId, temperature: 31m);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new CleanRoomWorkAreasQueryHandler(_fixture.DbContext)
            .Handle(new CleanRoomWorkAreasQuery(world.LocationId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var area = Assert.Single(result.Value);
        Assert.Equal("ISO5-A", area.Code);
        Assert.Equal(breachAt, area.LastReadingAt);
        Assert.False(area.LastReadingWithinLimits);
        Assert.True(area.HasOpenExcursion);
        Assert.Equal(2, area.Limits.Count);
    }

    // ---- World -----------------------------------------------------------------------------------

    private async Task<Guid> CreateAreaAsync(World world, bool gates)
    {
        var result = await WorkAreas().Handle(
            new CreateCleanRoomWorkAreaCommand(
                world.LocationId, "ISO5-A", "Laminar flow hood A", "طاولة أ", 5, 720, gates,
                [
                    new EnvironmentalLimitInput(EnvironmentalParameter.TemperatureCelsius, 16m, 25m),
                    new EnvironmentalLimitInput(EnvironmentalParameter.DifferentialPressurePascals, 10m, null),
                ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<EnvironmentalReadingOutcomeDto> RecordReadingAsync(Guid areaId, decimal temperature)
    {
        var result = await Readings().Handle(
            new RecordEnvironmentalReadingCommand(areaId, [
                new EnvironmentalReadingInput(EnvironmentalParameter.TemperatureCelsius, temperature),
                new EnvironmentalReadingInput(EnvironmentalParameter.DifferentialPressurePascals, 12m),
            ]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<Guid> CompoundAsync(World world, Guid? cleanRoomWorkAreaId)
    {
        var preparer = _currentUser.UserId;
        _currentUser.UserId = world.PreparerId;

        var order = await CreateOrder().Handle(
            new CreateCompoundingOrderCommand(world.VersionId, world.LocationId, 100m), CancellationToken.None);

        Assert.True(order.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecordPreparation().Handle(
            new RecordPreparationCommand(
                order.Value, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)],
                CleanRoomWorkAreaId: cleanRoomWorkAreaId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        _currentUser.UserId = preparer;

        return result.Value;
    }

    private async Task<World> BuildWorldAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var reasonCatalog = ClinicalCatalog.Create(
            "reason-preparation-rejection", "Preparation Rejection Reasons", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(reasonCatalog);

        var reason = ClinicalCatalogItem.Create(reasonCatalog.Id, "ENVIRONMENT", "Clean-room excursion");
        _fixture.DbContext.ClinicalCatalogItems.Add(reason);

        var preparer = AppUser.Create(
            "preparer", "hash", PersonName.Create("Pat", "Prep"), ContactInfo.Create("preparer@example.test"));
        var checker = AppUser.Create(
            "checker", "hash", PersonName.Create("Chris", "Check"), ContactInfo.Create("checker@example.test"));
        _fixture.DbContext.AppUsers.AddRange(preparer, checker);
        _currentUser.UserId = preparer.Id;

        var warehouse = Warehouse.Create("PH-COMP", "Compounding Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "IV", "IV Room", PharmacyServiceType.Inpatient, warehouse.Id, allowsCompounding: true);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("SOD-CL", "Sodium chloride 0.9%", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "NACL-A", "Saline 0.9%", item.Id, 1m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 5000m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var formula = await SaveFormula().Handle(
            new SaveFormulaCommand(null, "IV-NACL", "Sodium chloride infusion", null, CompoundingType.IvAdmixture, null, null),
            CancellationToken.None);

        Assert.True(formula.IsSuccess);

        var version = await SaveVersion().Handle(
            new SaveFormulaVersionCommand(
                formula.Value, null, "Add the drug to the bag and mix.", 100m, null,
                null, null, 240, null, null, [new FormulaIngredientInput(concept.Id, 10m, IsBaseSolution: true)]),
            CancellationToken.None);

        Assert.True(version.IsSuccess);

        var published = await VersionLifecycle().Handle(
            new PublishFormulaVersionCommand(version.Value), CancellationToken.None);

        Assert.True(published.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(version.Value, product.Id, location.Id, lot.Id, preparer.Id, checker.Id, reason.Id);
    }

    private sealed record World(
        Guid VersionId,
        Guid ProductId,
        Guid LocationId,
        Guid LotId,
        Guid PreparerId,
        Guid CheckerId,
        Guid RejectionReasonId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
