using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Compounding;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The hard limits a TPN admixture may not breach (spec §36; HIS-114).
///
/// <para>
/// The arithmetic these exercise already existed and is not re-derived here; what is new is that a
/// number nobody acted on now refuses a bag and names the limit. The vectors below are the published
/// clinical constants — dextrose monohydrate 3.4 kcal/g and 5.5 mOsm/g, crystalline amino acids
/// 4 kcal/g and 10 mOsm/g — so a passing test says the code agrees with the pharmacopoeia rather than
/// with itself.
/// </para>
/// </summary>
public class NutritionSafetyTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() =>
        new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private SaveFormulaCommandHandler SaveFormula() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private SaveFormulaVersionCommandHandler SaveVersion() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private FormulaVersionLifecycleHandler VersionLifecycle() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private CreateCompoundingOrderCommandHandler CreateOrder() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, _currentUser, _clock);

    private RecordPreparationCommandHandler RecordPreparation() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, Gateway(), _fixture.DocumentNumberGenerator, _currentUser, _clock,
            new NutritionSafetyEvaluator(_fixture.DbContext));

    private SaveNutritionComponentsCommandHandler SaveComponents() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private SaveNutritionProfileCommandHandler SaveProfile() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private SaveNutritionSafetyLimitCommandHandler SaveLimit() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private SetNutritionAccessRouteCommandHandler SetRoute() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private NutritionSafetyQueryHandler Safety() => new(new NutritionSafetyEvaluator(_fixture.DbContext));

    // ---- Known vectors ---------------------------------------------------------------------------

    /// <summary>
    /// Published constants, not the code's own output: 250 g dextrose monohydrate at 3.4 kcal/g and
    /// 5.5 mOsm/g, plus 50 g amino acids at 4 kcal/g and 10 mOsm/g, made up to 1,000 mL.
    /// 1,875 mOsm in one litre is 1,875 mOsm/L — a bag no peripheral vein will tolerate.
    /// </summary>
    [Fact]
    public async Task AConcentratedBag_AddsUpToThePublishedFigures()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        await ConfigureStandardProfilesAsync(world);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m);

        var result = await new GetNutritionOrderQueryHandler(_fixture.DbContext)
            .Handle(new GetNutritionOrderQuery(orderId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var calculation = result.Value.Calculation;

        Assert.Equal(1000m, calculation.TotalVolumeMl);
        Assert.Equal(1050m, calculation.TotalKilocalories);
        Assert.Equal(1875m, calculation.TotalMilliosmoles);
        Assert.Equal(1875m, calculation.OsmolarityMOsmPerL);
    }

    // ---- The osmolarity ceiling ------------------------------------------------------------------

    [Fact]
    public async Task ABagTooConcentratedForAPeripheralLine_IsRefusedAndTheLimitIsNamed()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        await ConfigureStandardProfilesAsync(world);
        await ConfigureOsmolarityCeilingAsync(NutritionAccessRoute.Peripheral, 900m);
        await SetRouteAsync(orderId, NutritionAccessRoute.Peripheral);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m);

        var safety = await Safety().Handle(new NutritionSafetyQuery(orderId), CancellationToken.None);

        var check = Assert.Single(safety.Value.Checks);
        Assert.Equal(NutritionLimitOutcome.Breached, check.Outcome);
        Assert.Equal(1875m, check.Value);
        Assert.Equal(900m, check.MaximumValue);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(prepared.IsFailure);
        Assert.Equal("CompoundedPreparation.NutritionLimitBreached", prepared.FirstError.Code);
        Assert.Contains("1875", prepared.FirstError.Message);
        Assert.Contains("peripheral", prepared.FirstError.Message);
    }

    /// <summary>The same bag, the same numbers, a different vein. That is the whole point of the route.</summary>
    [Fact]
    public async Task TheSameBagDownACentralLine_IsMade()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        await ConfigureStandardProfilesAsync(world);
        await ConfigureOsmolarityCeilingAsync(NutritionAccessRoute.Peripheral, 900m);
        await ConfigureOsmolarityCeilingAsync(NutritionAccessRoute.Central, 2500m);
        await SetRouteAsync(orderId, NutritionAccessRoute.Central);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m);

        var safety = await Safety().Handle(new NutritionSafetyQuery(orderId), CancellationToken.None);

        var check = Assert.Single(safety.Value.Checks);
        Assert.Equal(NutritionLimitOutcome.WithinLimit, check.Outcome);
        Assert.True(safety.Value.IsSafe);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(prepared.IsSuccess);
    }

    /// <summary>
    /// A bag with no route recorded is governed by neither ceiling. It says so, and it does not
    /// refuse: the limits did not judge the bag unsafe, they were never applicable to it.
    /// </summary>
    [Fact]
    public async Task ABagWithNoAccessRoute_SaysTheCeilingCouldNotBeApplied_AndIsStillMade()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        await ConfigureStandardProfilesAsync(world);
        await ConfigureOsmolarityCeilingAsync(NutritionAccessRoute.Peripheral, 900m);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m);

        var safety = await Safety().Handle(new NutritionSafetyQuery(orderId), CancellationToken.None);

        var check = Assert.Single(safety.Value.Unevaluable);
        Assert.Contains("No access route", check.Message);
        Assert.True(safety.Value.IsSafe);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(prepared.IsSuccess);
    }

    [Fact]
    public async Task AnOsmolarityCeilingWithNoAccessRoute_IsRefusedAtConfigurationTime()
    {
        await BuildWorldAsync();

        var result = await SaveLimit().Handle(
            new SaveNutritionSafetyLimitCommand(null, NutritionSafetyLimitType.Osmolarity, null, 900m, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("NutritionSafetyLimit.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task AnUnconfiguredComponent_LeavesTheCeilingUnevaluable_RatherThanPassingTheBag()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        // Only dextrose is governed; the amino acids are not.
        await SaveProfileAsync(world.DextroseItemId, world.GramItemId, kcal: 3.4m, mosm: 5.5m, ml: 2m);
        await ConfigureOsmolarityCeilingAsync(NutritionAccessRoute.Peripheral, 900m);
        await SetRouteAsync(orderId, NutritionAccessRoute.Peripheral);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m);

        var safety = await Safety().Handle(new NutritionSafetyQuery(orderId), CancellationToken.None);

        var check = Assert.Single(safety.Value.Unevaluable);
        Assert.Contains("Amino acids", check.Message);
        Assert.True(safety.Value.IsSafe);
    }

    // ---- Calcium-phosphate precipitation ---------------------------------------------------------

    /// <summary>
    /// 20 mEq calcium and 30 mmol phosphate in one litre is a product of 600 — well above any
    /// configured ceiling, and the classic fatal precipitation.
    /// </summary>
    [Fact]
    public async Task ABagAtRiskOfPrecipitating_IsRefusedAndTheLimitIsNamed()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        await ConfigureStandardProfilesAsync(world);
        await ConfigureElectrolyteProfilesAsync(world);
        await ConfigureLimitAsync(NutritionSafetyLimitType.CalciumPhosphateProduct, null, 200m);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m, calcium: 20m, phosphate: 30m);

        var safety = await Safety().Handle(new NutritionSafetyQuery(orderId), CancellationToken.None);

        var check = Assert.Single(safety.Value.Breaches);
        Assert.Equal(NutritionSafetyLimitType.CalciumPhosphateProduct, check.LimitType);
        Assert.Equal(600m, check.Value);
        Assert.Contains("precipitating", check.Message);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(prepared.IsFailure);
        Assert.Equal("CompoundedPreparation.NutritionLimitBreached", prepared.FirstError.Code);
    }

    /// <summary>It takes both to precipitate. One alone is not a risk and is not reported as one.</summary>
    [Fact]
    public async Task ABagWithCalciumAndNoPhosphate_HasNothingToPrecipitate()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        await ConfigureStandardProfilesAsync(world);
        await ConfigureElectrolyteProfilesAsync(world);
        await ConfigureLimitAsync(NutritionSafetyLimitType.CalciumPhosphateProduct, null, 200m);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m, calcium: 20m);

        var safety = await Safety().Handle(new NutritionSafetyQuery(orderId), CancellationToken.None);

        var check = Assert.Single(safety.Value.Checks);
        Assert.Equal(NutritionLimitOutcome.WithinLimit, check.Outcome);
    }

    /// <summary>
    /// A calcium component whose precipitation factor nobody configured cannot be judged. Saying so
    /// is the honest answer; passing the bag would be a check that exists only on paper.
    /// </summary>
    [Fact]
    public async Task ACalciumComponentWithNoConfiguredFactor_CannotBeEvaluated()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        await ConfigureStandardProfilesAsync(world);

        // Roles set, factors not.
        await SaveProfileAsync(world.CalciumItemId, world.GramItemId, kcal: 0m, mosm: 1m, ml: 1m,
            role: NutritionComponentRole.Calcium);
        await SaveProfileAsync(world.PhosphateItemId, world.GramItemId, kcal: 0m, mosm: 1m, ml: 1m,
            role: NutritionComponentRole.Phosphate, factor: 1m);

        await ConfigureLimitAsync(NutritionSafetyLimitType.CalciumPhosphateProduct, null, 200m);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m, calcium: 20m, phosphate: 30m);

        var safety = await Safety().Handle(new NutritionSafetyQuery(orderId), CancellationToken.None);

        var check = Assert.Single(safety.Value.Unevaluable);
        Assert.Contains("precipitation factor", check.Message);
        Assert.True(safety.Value.IsSafe);
    }

    [Fact]
    public async Task APrecipitationFactorWithNoRole_IsRefusedAtConfigurationTime()
    {
        var world = await BuildWorldAsync();

        var result = await SaveProfile().Handle(
            new SaveNutritionProfileCommand(
                null, world.CalciumItemId, world.GramItemId, 0m, 1m, 1m, null,
                NutritionComponentRole.Other, 0.5m),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("NutritionComponentProfile.InvalidRequest", result.FirstError.Code);
    }

    // ---- The factor snapshot ---------------------------------------------------------------------

    /// <summary>
    /// A profile is edited in place, so without a snapshot a bag made last month can only be explained
    /// with this month's numbers. The factors that produced the totals are copied onto the batch.
    /// </summary>
    [Fact]
    public async Task APreparedBag_KeepsTheFactorsThatProducedItsTotals_EvenAfterTheyChange()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world);

        await ConfigureStandardProfilesAsync(world);
        await SaveComponentsAsync(world, orderId, dextroseGrams: 250m, aminoAcidGrams: 50m);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(prepared.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // The governance changes its mind about dextrose afterwards.
        var profile = await _fixture.DbContext.NutritionComponentProfiles
            .FirstAsync(p => p.NutritionComponentItemId == world.DextroseItemId);

        var updated = await SaveProfile().Handle(
            new SaveNutritionProfileCommand(profile.Id, world.DextroseItemId, world.GramItemId, 3.85m, 5.5m, 2m, "Revised"),
            CancellationToken.None);

        Assert.True(updated.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var factors = await _fixture.DbContext.PreparationNutritionFactors.AsNoTracking()
            .Where(f => f.CompoundedPreparationId == prepared.Value)
            .ToListAsync();

        Assert.Equal(2, factors.Count);

        var dextrose = factors.Single(f => f.NutritionComponentItemId == world.DextroseItemId);
        Assert.Equal(3.4m, dextrose.KilocaloriesPerUnit);
        Assert.Equal(250m, dextrose.Amount);
        Assert.Equal("Dextrose", dextrose.ComponentName);
    }

    // ---- Helpers ---------------------------------------------------------------------------------

    private async Task ConfigureStandardProfilesAsync(World world)
    {
        // Dextrose monohydrate: 3.4 kcal/g, 5.5 mOsm/g. Crystalline amino acids: 4 kcal/g, 10 mOsm/g.
        // Volumes chosen so 250 g plus 50 g makes exactly one litre.
        await SaveProfileAsync(world.DextroseItemId, world.GramItemId, kcal: 3.4m, mosm: 5.5m, ml: 2m);
        await SaveProfileAsync(world.AminoAcidItemId, world.GramItemId, kcal: 4m, mosm: 10m, ml: 10m);
    }

    private async Task ConfigureElectrolyteProfilesAsync(World world)
    {
        // One "gram" of the calcium additive carries one mEq, and of the phosphate one mmol, so the
        // arithmetic in the tests reads as the clinical numbers it represents.
        await SaveProfileAsync(world.CalciumItemId, world.GramItemId, kcal: 0m, mosm: 1m, ml: 0m,
            role: NutritionComponentRole.Calcium, factor: 1m);
        await SaveProfileAsync(world.PhosphateItemId, world.GramItemId, kcal: 0m, mosm: 1m, ml: 0m,
            role: NutritionComponentRole.Phosphate, factor: 1m);
    }

    private async Task SaveProfileAsync(
        Guid componentItemId,
        Guid unitItemId,
        decimal kcal,
        decimal mosm,
        decimal ml,
        NutritionComponentRole role = NutritionComponentRole.Other,
        decimal? factor = null)
    {
        var result = await SaveProfile().Handle(
            new SaveNutritionProfileCommand(
                null, componentItemId, unitItemId, kcal, mosm, ml, "Test configuration", role, factor),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private Task ConfigureOsmolarityCeilingAsync(NutritionAccessRoute route, decimal ceiling) =>
        ConfigureLimitAsync(NutritionSafetyLimitType.Osmolarity, route, ceiling);

    private async Task ConfigureLimitAsync(NutritionSafetyLimitType type, NutritionAccessRoute? route, decimal ceiling)
    {
        var result = await SaveLimit().Handle(
            new SaveNutritionSafetyLimitCommand(null, type, route, ceiling, "Test policy"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task SetRouteAsync(Guid orderId, NutritionAccessRoute route)
    {
        var result = await SetRoute().Handle(new SetNutritionAccessRouteCommand(orderId, route), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task SaveComponentsAsync(
        World world,
        Guid orderId,
        decimal dextroseGrams,
        decimal aminoAcidGrams,
        decimal? calcium = null,
        decimal? phosphate = null)
    {
        var inputs = new List<NutritionComponentInput>
        {
            new(world.DextroseItemId, dextroseGrams, world.GramItemId),
            new(world.AminoAcidItemId, aminoAcidGrams, world.GramItemId),
        };

        if (calcium is { } ca)
            inputs.Add(new NutritionComponentInput(world.CalciumItemId, ca, world.GramItemId));

        if (phosphate is { } po4)
            inputs.Add(new NutritionComponentInput(world.PhosphateItemId, po4, world.GramItemId));

        var result = await SaveComponents().Handle(
            new SaveNutritionComponentsCommand(orderId, inputs), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> RequestBatchAsync(World world)
    {
        var result = await CreateOrder().Handle(
            new CreateCompoundingOrderCommand(world.VersionId, world.LocationId, 100m), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<World> BuildWorldAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var nutritionCatalog = ClinicalCatalog.Create(
            "nutrition-component-type", "Nutrition Components", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(nutritionCatalog);

        var dextrose = ClinicalCatalogItem.Create(nutritionCatalog.Id, "DEXTROSE", "Dextrose");
        var aminoAcid = ClinicalCatalogItem.Create(nutritionCatalog.Id, "AMINO-ACID", "Amino acids");
        var calcium = ClinicalCatalogItem.Create(nutritionCatalog.Id, "CALCIUM", "Calcium gluconate");
        var phosphate = ClinicalCatalogItem.Create(nutritionCatalog.Id, "PHOSPHATE", "Potassium phosphate");

        var doseUnitCatalog = await _fixture.DbContext.ClinicalCatalogs.FirstAsync(c => c.Code == "dose-unit");
        var gram = ClinicalCatalogItem.Create(doseUnitCatalog.Id, "G", "g");

        _fixture.DbContext.ClinicalCatalogItems.AddRange(dextrose, aminoAcid, calcium, phosphate, gram);

        var preparer = AppUser.Create(
            "preparer", "hash", PersonName.Create("Pat", "Prep"), ContactInfo.Create("preparer@example.test"));
        _fixture.DbContext.AppUsers.Add(preparer);
        _currentUser.UserId = preparer.Id;

        var warehouse = Warehouse.Create("PH-COMP", "Compounding Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "IV", "IV Room", PharmacyServiceType.Inpatient, warehouse.Id, allowsCompounding: true);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("STERILE-WATER", "Sterile water for injection", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "SWFI", "Sterile water 1 L", item.Id, 1m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 5000m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var formula = await SaveFormula().Handle(
            new SaveFormulaCommand(null, "TPN", "Parenteral nutrition", null, CompoundingType.ParenteralNutrition, null, null),
            CancellationToken.None);

        Assert.True(formula.IsSuccess);

        var version = await SaveVersion().Handle(
            new SaveFormulaVersionCommand(
                formula.Value, null, "Compound in the order the worksheet gives.", 100m, null,
                null, null, 24, null, null, [new FormulaIngredientInput(concept.Id, 10m, IsBaseSolution: true)]),
            CancellationToken.None);

        Assert.True(version.IsSuccess);

        var published = await VersionLifecycle().Handle(
            new PublishFormulaVersionCommand(version.Value), CancellationToken.None);

        Assert.True(published.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            version.Value, product.Id, location.Id, lot.Id,
            dextrose.Id, aminoAcid.Id, calcium.Id, phosphate.Id, gram.Id);
    }

    private sealed record World(
        Guid VersionId,
        Guid ProductId,
        Guid LocationId,
        Guid LotId,
        Guid DextroseItemId,
        Guid AminoAcidItemId,
        Guid CalciumItemId,
        Guid PhosphateItemId,
        Guid GramItemId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
