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
/// The controls a chemotherapy or nutrition batch has to pass (spec §35, §36): verified patient
/// parameters, an answered containment checklist, a six-dimension independent double check, and
/// totals that come only from governed configuration.
/// </summary>
public class HazardousAndNutritionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private CreateCompoundingOrderCommandHandler CreateOrder() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _fixture.DocumentNumberGenerator, _currentUser, _clock);

    private RecordPreparationCommandHandler RecordPreparation() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, Gateway(), _fixture.DocumentNumberGenerator, _currentUser, _clock, new NutritionSafetyEvaluator(_fixture.DbContext));

    private PreparationLifecycleHandler PreparationLifecycle() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, new EnvironmentalReleaseGate(_fixture.DbContext), new OncologyProtocolReleaseGate(_fixture.DbContext));

    private RecordPreparationParametersCommandHandler RecordParameters() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private VerifyPreparationParametersCommandHandler VerifyParameters() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private AnswerSafetyCheckCommandHandler AnswerSafetyCheck() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private SaveNutritionComponentsCommandHandler SaveComponents() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private SaveNutritionProfileCommandHandler SaveProfile() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private GetNutritionOrderQueryHandler GetNutrition() => new(_fixture.DbContext);

    // ---- Hazardous preconditions ---------------------------------------------------------------

    [Fact]
    public async Task RecordPreparation_HazardousWithoutVerifiedParameters_IsRefused()
    {
        var world = await BuildWorldAsync(CompoundingType.Hazardous);
        var orderId = await RequestBatchAsync(world);
        await AnswerEverySafetyCheckAsync(orderId);

        var result = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompoundedPreparation.ParametersNotVerified", result.FirstError.Code);
    }

    [Fact]
    public async Task RecordPreparation_HazardousWithAnUnansweredMandatoryCheck_IsRefused()
    {
        var world = await BuildWorldAsync(CompoundingType.Hazardous);
        var orderId = await RequestBatchAsync(world);
        await RecordAndVerifyParametersAsync(world, orderId);

        var result = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompoundedPreparation.SafetyChecklistIncomplete", result.FirstError.Code);
    }

    [Fact]
    public async Task CreateOrder_Hazardous_AttachesTheConfiguredChecklist()
    {
        var world = await BuildWorldAsync(CompoundingType.Hazardous);
        var orderId = await RequestBatchAsync(world);

        var checks = await _fixture.DbContext.PreparationSafetyChecks.AsNoTracking()
            .Where(c => c.CompoundingOrderId == orderId)
            .ToListAsync();

        Assert.Equal(2, checks.Count);
        Assert.All(checks, check => Assert.Equal(SafetyCheckStatus.Pending, check.Status));
    }

    [Fact]
    public async Task CreateOrder_NonHazardous_HasNoChecklist()
    {
        var world = await BuildWorldAsync(CompoundingType.IvAdmixture);
        var orderId = await RequestBatchAsync(world);

        var any = await _fixture.DbContext.PreparationSafetyChecks.AsNoTracking()
            .AnyAsync(c => c.CompoundingOrderId == orderId);

        Assert.False(any);
    }

    [Fact]
    public async Task AnswerSafetyCheck_NotApplicableOnAMandatoryItemWithoutAReason_IsRefused()
    {
        var world = await BuildWorldAsync(CompoundingType.Hazardous);
        var orderId = await RequestBatchAsync(world);

        var check = await _fixture.DbContext.PreparationSafetyChecks.AsNoTracking()
            .FirstAsync(c => c.CompoundingOrderId == orderId);

        var result = await AnswerSafetyCheck().Handle(
            new AnswerSafetyCheckCommand(check.Id, SafetyCheckStatus.NotApplicable), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PreparationSafetyCheck.InvalidAnswer", result.FirstError.Code);
    }

    [Fact]
    public async Task RecordParameters_AfterVerification_ClearsIt()
    {
        var world = await BuildWorldAsync(CompoundingType.Hazardous);
        var orderId = await RequestBatchAsync(world);
        await RecordAndVerifyParametersAsync(world, orderId);

        var reRecorded = await RecordParameters().Handle(
            new RecordPreparationParametersCommand(
                orderId, 170m, 68m, _clock.UtcNow, null, 1.8m, world.BsaFormulaItemId, []),
            CancellationToken.None);

        Assert.True(reRecorded.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var context = await _fixture.DbContext.PreparationClinicalContexts.AsNoTracking()
            .FirstAsync(c => c.CompoundingOrderId == orderId);

        Assert.False(context.IsVerified);
    }

    [Fact]
    public async Task RecordParameters_ABsaWithoutItsFormula_IsRefused()
    {
        var world = await BuildWorldAsync(CompoundingType.Hazardous);
        var orderId = await RequestBatchAsync(world);

        var result = await RecordParameters().Handle(
            new RecordPreparationParametersCommand(orderId, 170m, 70m, _clock.UtcNow, null, 1.82m, null, []),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PreparationClinicalContext.InvalidRequest", result.FirstError.Code);
    }

    // ---- The independent double check ----------------------------------------------------------

    [Fact]
    public async Task Release_HazardousWithoutEveryCheckDimension_IsRefused()
    {
        var world = await BuildWorldAsync(CompoundingType.Hazardous);
        var preparationId = await PrepareHazardousBatchAsync(world);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(
                preparationId,
                [PreparationCheckDimension.Drug, PreparationCheckDimension.Dose]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompoundedPreparation.DoubleCheckIncomplete", result.FirstError.Code);
    }

    [Fact]
    public async Task Release_HazardousWithEveryCheckDimension_RecordsThemIndividually()
    {
        var world = await BuildWorldAsync(CompoundingType.Hazardous);
        var preparationId = await PrepareHazardousBatchAsync(world);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(preparationId, [.. PreparationCheckDimensions.All]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var checks = await _fixture.DbContext.PreparationVerificationChecks.AsNoTracking()
            .Where(c => c.CompoundedPreparationId == preparationId)
            .ToListAsync();

        Assert.Equal(PreparationCheckDimensions.All.Count, checks.Count);
        Assert.All(checks, check => Assert.Equal(world.CheckerId, check.CheckedByUserId));
    }

    [Fact]
    public async Task Release_NonHazardous_NeedsNoCheckDimensions()
    {
        var world = await BuildWorldAsync(CompoundingType.IvAdmixture);
        var orderId = await RequestBatchAsync(world);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(prepared.IsSuccess);
        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(prepared.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    // ---- Nutrition -----------------------------------------------------------------------------

    [Fact]
    public async Task Nutrition_WithGovernedProfiles_AddsUpTheBag()
    {
        var world = await BuildWorldAsync(CompoundingType.ParenteralNutrition);
        var orderId = await RequestBatchAsync(world);

        await SaveProfileAsync(world.DextroseItemId, world.GramItemId, kcal: 3.4m, mosm: 5.5m, ml: 2m);
        await SaveProfileAsync(world.AminoAcidItemId, world.GramItemId, kcal: 4m, mosm: 10m, ml: 10m);

        var saved = await SaveComponents().Handle(
            new SaveNutritionComponentsCommand(orderId, [
                new NutritionComponentInput(world.DextroseItemId, 100m, world.GramItemId),
                new NutritionComponentInput(world.AminoAcidItemId, 50m, world.GramItemId),
            ]),
            CancellationToken.None);

        Assert.True(saved.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await GetNutrition().Handle(new GetNutritionOrderQuery(orderId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var calculation = result.Value.Calculation;

        // 100 g dextrose at 2 mL/g plus 50 g amino acid at 10 mL/g.
        Assert.Equal(700m, calculation.TotalVolumeMl);
        Assert.Equal(540m, calculation.TotalKilocalories);
        Assert.Equal(1050m, calculation.TotalMilliosmoles);
        Assert.Equal(1500m, calculation.OsmolarityMOsmPerL);
        Assert.Empty(calculation.UnconfiguredComponents);
    }

    [Fact]
    public async Task Nutrition_WithAComponentThatHasNoProfile_ReportsItAndCalculatesNothing()
    {
        var world = await BuildWorldAsync(CompoundingType.ParenteralNutrition);
        var orderId = await RequestBatchAsync(world);

        await SaveProfileAsync(world.DextroseItemId, world.GramItemId, kcal: 3.4m, mosm: 5.5m, ml: 2m);

        await SaveComponents().Handle(
            new SaveNutritionComponentsCommand(orderId, [
                new NutritionComponentInput(world.DextroseItemId, 100m, world.GramItemId),
                new NutritionComponentInput(world.AminoAcidItemId, 50m, world.GramItemId),
            ]),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await GetNutrition().Handle(new GetNutritionOrderQuery(orderId), CancellationToken.None);

        var calculation = result.Value.Calculation;

        Assert.Null(calculation.TotalVolumeMl);
        Assert.Null(calculation.TotalKilocalories);
        Assert.Null(calculation.OsmolarityMOsmPerL);
        Assert.Contains("Amino acids", calculation.UnconfiguredComponents);
    }

    [Fact]
    public async Task RecordPreparation_ForANutritionBatch_SnapshotsTheCalculatedTotals()
    {
        var world = await BuildWorldAsync(CompoundingType.ParenteralNutrition);
        var orderId = await RequestBatchAsync(world);

        await SaveProfileAsync(world.DextroseItemId, world.GramItemId, kcal: 3.4m, mosm: 5.5m, ml: 2m);

        await SaveComponents().Handle(
            new SaveNutritionComponentsCommand(orderId, [
                new NutritionComponentInput(world.DextroseItemId, 100m, world.GramItemId),
            ]),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(prepared.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var preparation = await _fixture.DbContext.CompoundedPreparations.AsNoTracking()
            .FirstAsync(p => p.Id == prepared.Value);

        Assert.Equal(200m, preparation.TotalVolumeMl);
        Assert.Equal(340m, preparation.TotalKilocalories);
        Assert.Equal(2750m, preparation.OsmolarityMOsmPerL);
    }

    [Fact]
    public async Task SaveNutritionProfile_TwiceForTheSameComponentAndUnit_IsRefused()
    {
        var world = await BuildWorldAsync(CompoundingType.ParenteralNutrition);

        await SaveProfileAsync(world.DextroseItemId, world.GramItemId, kcal: 3.4m, mosm: 5.5m, ml: 2m);

        var duplicate = await SaveProfile().Handle(
            new SaveNutritionProfileCommand(null, world.DextroseItemId, world.GramItemId, 3.4m, 5.5m, 2m, null),
            CancellationToken.None);

        Assert.True(duplicate.IsFailure);
        Assert.Equal("NutritionComponentProfile.Duplicate", duplicate.FirstError.Code);
    }

    [Fact]
    public async Task SaveNutritionProfile_WithNoFactorAtAll_IsRefused()
    {
        var world = await BuildWorldAsync(CompoundingType.ParenteralNutrition);

        var result = await SaveProfile().Handle(
            new SaveNutritionProfileCommand(null, world.DextroseItemId, world.GramItemId, null, null, null, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("NutritionComponentProfile.InvalidRequest", result.FirstError.Code);
    }

    // ---- Helpers -------------------------------------------------------------------------------

    private async Task SaveProfileAsync(Guid componentItemId, Guid unitItemId, decimal kcal, decimal mosm, decimal ml)
    {
        var result = await SaveProfile().Handle(
            new SaveNutritionProfileCommand(null, componentItemId, unitItemId, kcal, mosm, ml, "Test configuration"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> RequestBatchAsync(World world)
    {
        var result = await CreateOrder().Handle(
            new CreateCompoundingOrderCommand(world.VersionId, world.LocationId, 100m, world.PatientId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task RecordAndVerifyParametersAsync(World world, Guid orderId)
    {
        var recorded = await RecordParameters().Handle(
            new RecordPreparationParametersCommand(
                orderId, 170m, 70m, _clock.UtcNow.AddHours(-2), null, 1.82m, world.BsaFormulaItemId,
                [new PreparationLabValueInput("Serum creatinine", 88m, null, "umol/L", _clock.UtcNow.AddHours(-6))]),
            CancellationToken.None);

        Assert.True(recorded.IsSuccess);

        var verified = await VerifyParameters().Handle(
            new VerifyPreparationParametersCommand(orderId), CancellationToken.None);

        Assert.True(verified.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task AnswerEverySafetyCheckAsync(Guid orderId)
    {
        var checks = await _fixture.DbContext.PreparationSafetyChecks.AsNoTracking()
            .Where(c => c.CompoundingOrderId == orderId)
            .Select(c => c.Id)
            .ToListAsync();

        foreach (var checkId in checks)
        {
            var result = await AnswerSafetyCheck().Handle(
                new AnswerSafetyCheckCommand(checkId, SafetyCheckStatus.Confirmed), CancellationToken.None);

            Assert.True(result.IsSuccess);
        }

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> PrepareHazardousBatchAsync(World world)
    {
        var orderId = await RequestBatchAsync(world);
        await RecordAndVerifyParametersAsync(world, orderId);
        await AnswerEverySafetyCheckAsync(orderId);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(prepared.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return prepared.Value;
    }

    private async Task<World> BuildWorldAsync(CompoundingType compoundingType)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var safetyCatalog = ClinicalCatalog.Create(
            "preparation-safety-check", "Hazardous Preparation Checks", null, null, isSystem: true);
        var bsaCatalog = ClinicalCatalog.Create("bsa-formula", "BSA Formulas", null, null, isSystem: true);
        var nutritionCatalog = ClinicalCatalog.Create(
            "nutrition-component-type", "Nutrition Components", null, null, isSystem: true);

        _fixture.DbContext.ClinicalCatalogs.AddRange(safetyCatalog, bsaCatalog, nutritionCatalog);

        var ppe = ClinicalCatalogItem.Create(safetyCatalog.Id, "PPE-WORN", "PPE worn");
        var cstd = ClinicalCatalogItem.Create(safetyCatalog.Id, "CSTD-USED", "Closed-system transfer device used");
        var mosteller = ClinicalCatalogItem.Create(bsaCatalog.Id, "MOSTELLER", "Mosteller");
        var dextrose = ClinicalCatalogItem.Create(nutritionCatalog.Id, "DEXTROSE", "Dextrose");
        var aminoAcid = ClinicalCatalogItem.Create(nutritionCatalog.Id, "AMINO-ACID", "Amino acids");
        var doseUnitCatalog = await _fixture.DbContext.ClinicalCatalogs.FirstAsync(c => c.Code == "dose-unit");
        var gram = ClinicalCatalogItem.Create(doseUnitCatalog.Id, "G", "g");

        _fixture.DbContext.ClinicalCatalogItems.AddRange(ppe, cstd, mosteller, dextrose, aminoAcid, gram);

        var preparer = AppUser.Create(
            "preparer", "hash", PersonName.Create("Pat", "Prep"), ContactInfo.Create("preparer@example.test"));
        var checker = AppUser.Create(
            "checker", "hash", PersonName.Create("Chris", "Check"), ContactInfo.Create("checker@example.test"));
        _fixture.DbContext.AppUsers.AddRange(preparer, checker);
        _currentUser.UserId = preparer.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);

        var warehouse = Warehouse.Create("PH-ONC", "Oncology Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "ONC", "Oncology Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id,
            allowsHazardous: true, allowsCompounding: true);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("CYCLO", "Cyclophosphamide 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "CYCLO-A", "Endoxan", item.Id, 1m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-ONC", new DateOnly(2027, 6, 30));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 500m));

        var formula = CompoundingFormula.Create("ONC-1", "Cyclophosphamide infusion", compoundingType);
        _fixture.DbContext.CompoundingFormulas.Add(formula);
        await _fixture.DbContext.SaveChangesAsync();

        var version = CompoundingFormulaVersion.CreateDraft(
            formula.Id, 1, "Reconstitute and add to the bag.", 100m, beyondUseHours: 24);
        _fixture.DbContext.CompoundingFormulaVersions.Add(version);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.CompoundingFormulaIngredients.Add(
            CompoundingFormulaIngredient.Create(version.Id, concept.Id, 10m));
        await _fixture.DbContext.SaveChangesAsync();

        version.Publish(preparer.Id, _clock.UtcNow, hasIngredients: true);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            formula.Id, version.Id, product.Id, item.Id, warehouse.Id, location.Id, lot.Id, patient.Id,
            checker.Id, mosteller.Id, dextrose.Id, aminoAcid.Id, gram.Id);
    }

    private sealed record World(
        Guid FormulaId,
        Guid VersionId,
        Guid ProductId,
        Guid ItemId,
        Guid WarehouseId,
        Guid LocationId,
        Guid LotId,
        Guid PatientId,
        Guid CheckerId,
        Guid BsaFormulaItemId,
        Guid DextroseItemId,
        Guid AminoAcidItemId,
        Guid GramItemId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
