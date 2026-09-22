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
/// Oncology protocols and cycles (spec §35; HIS-113): an approved regimen library, a compounding
/// order placed in a cycle and day, and what the regimen's band makes of the dose in front of it.
///
/// <para>
/// The world's formula is an IV admixture rather than a hazardous one deliberately. A hazardous
/// formula demands verified patient parameters and a completed containment checklist before a batch
/// may be recorded at all -- real, already built, and <c>HazardousAndNutritionTests</c>' subject.
/// Re-exercising it here would bury the band check under ceremony that has nothing to do with it.
/// </para>
/// </summary>
public class OncologyProtocolTests : IDisposable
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
        new(_fixture.UnitOfWork, _fixture.DbContext, Gateway(), _fixture.DocumentNumberGenerator, _currentUser, _clock, new NutritionSafetyEvaluator(_fixture.DbContext));

    private RecordPreparationParametersCommandHandler RecordParameters() =>
        new(_fixture.UnitOfWork, _fixture.DbContext);

    private PreparationLifecycleHandler PreparationLifecycle() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock,
            new EnvironmentalReleaseGate(_fixture.DbContext), new OncologyProtocolReleaseGate(_fixture.DbContext));

    private SaveOncologyProtocolCommandHandler SaveProtocol() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private SaveOncologyProtocolVersionCommandHandler SaveProtocolVersion() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private OncologyProtocolVersionLifecycleHandler ProtocolLifecycle() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private PlaceOrderInProtocolCommandHandler Place() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, new OncologyDoseBandEvaluator(_fixture.DbContext), _clock);

    private DoseDeviationHandler Deviations() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    // ---- The library -----------------------------------------------------------------------------

    [Fact]
    public async Task APublishedVersion_IsImmutable_AndTheNextEditBecomesANewVersion()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 90m);

        var edit = await SaveProtocolVersion().Handle(
            new SaveOncologyProtocolVersionCommand(
                world.ProtocolId, versionId, 21, 6, null, null,
                [new OncologyProtocolDayInput(1, null, [Band(world, 80m, 60m, 90m)])]),
            CancellationToken.None);

        Assert.True(edit.IsFailure);
        Assert.Equal("OncologyProtocolVersion.Immutable", edit.FirstError.Code);

        _fixture.DbContext.ChangeTracker.Clear();

        var next = await SaveProtocolVersion().Handle(
            new SaveOncologyProtocolVersionCommand(
                world.ProtocolId, null, 21, 6, null, null,
                [new OncologyProtocolDayInput(1, null, [Band(world, 80m, 60m, 90m)])]),
            CancellationToken.None);

        Assert.True(next.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var versions = await _fixture.DbContext.OncologyProtocolVersions.AsNoTracking()
            .Where(v => v.OncologyProtocolId == world.ProtocolId)
            .ToListAsync();

        Assert.Equal([1, 2], versions.Select(v => v.Version).OrderBy(v => v));
    }

    [Fact]
    public async Task ADraftVersion_CannotBeTreatedUnder()
    {
        var world = await BuildWorldAsync();

        var draft = await SaveProtocolVersion().Handle(
            new SaveOncologyProtocolVersionCommand(
                world.ProtocolId, null, 21, 6, null, null,
                [new OncologyProtocolDayInput(1, null, [Band(world, 80m, 60m, 90m)])]),
            CancellationToken.None);

        Assert.True(draft.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, draft.Value, 1, 1), CancellationToken.None);

        Assert.True(placed.IsFailure);
        Assert.Equal("OncologyProtocolVersion.NotPublished", placed.FirstError.Code);
    }

    [Fact]
    public async Task ADayOutsideTheCycle_IsRefused()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 90m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 22), CancellationToken.None);

        Assert.True(placed.IsFailure);
        Assert.Equal("OncologyProtocolVersion.DayOutsideCycle", placed.FirstError.Code);
    }

    // ---- The band check --------------------------------------------------------------------------

    /// <summary>
    /// The dose judged is what the order actually puts in the bag: the recipe's quantity scaled from
    /// the version's expected yield to the batch requested. No second "ordered dose" field to drift.
    /// </summary>
    [Fact]
    public async Task ADoseInsideTheBand_IsWithinBand_AndTheReleaseNeedsNoCeremony()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 90m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        Assert.True(placed.IsSuccess);

        var check = Assert.Single(placed.Value);
        Assert.Equal(OncologyDoseVerdict.WithinBand, check.Verdict);
        Assert.Equal(80m, check.OrderedDose);
        Assert.False(check.IsOffProtocol);
        Assert.True(check.IsResolved);

        await ReleaseAndAssertAsync(world, orderId, shouldSucceed: true);
    }

    [Fact]
    public async Task ADoseAboveTheBand_IsAboveBand_AndHoldsTheReleaseUntilItIsExplained()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 70m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        Assert.True(placed.IsSuccess);

        var check = Assert.Single(placed.Value);
        Assert.Equal(OncologyDoseVerdict.AboveBand, check.Verdict);
        Assert.Equal(70m, check.AllowedMaximum);
        Assert.True(check.IsOffProtocol);
        Assert.False(check.IsResolved);

        await ReleaseAndAssertAsync(world, orderId, shouldSucceed: false, "CompoundedPreparation.OffProtocolDose");
    }

    [Fact]
    public async Task ADoseBelowTheBand_IsBelowBand()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(world, minimumDose: 90m, maximumDose: 120m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        Assert.True(placed.IsSuccess);
        Assert.Equal(OncologyDoseVerdict.BelowBand, Assert.Single(placed.Value).Verdict);
    }

    [Fact]
    public async Task ADrugTheRegimenDoesNotCallForOnThatDay_IsNoBandForThisDay()
    {
        var world = await BuildWorldAsync();

        // The regimen's day 1 calls for a different drug entirely.
        var other = MedicationConcept.Create("OTHER", "Some other cytotoxic", world.DoseFormId, world.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(other);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 90m, conceptId: other.Id);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        Assert.True(placed.IsSuccess);

        var check = Assert.Single(placed.Value);
        Assert.Equal(OncologyDoseVerdict.NoBandForThisDay, check.Verdict);
        Assert.True(check.IsOffProtocol);
    }

    /// <summary>
    /// The system does not compute body surface area (spec §35, and <c>PreparationClinicalContext</c>
    /// says so outright). Without a verified one, a per-square-metre band cannot be applied — and
    /// saying so is the honest answer, not passing the dose.
    /// </summary>
    [Fact]
    public async Task APerSquareMetreBand_WithNoRecordedBsa_SaysItCannotBeEvaluated()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(
            world, minimumDose: 30m, maximumDose: 50m, basis: OncologyDoseBasis.PerSquareMetre);

        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        Assert.True(placed.IsSuccess);

        var check = Assert.Single(placed.Value);
        Assert.Equal(OncologyDoseVerdict.CannotEvaluate, check.Verdict);
        Assert.Contains("body surface area", check.Explanation);

        // And it does not block: "this could not be judged" is not "this dose is wrong".
        Assert.False(check.IsOffProtocol);
        await ReleaseAndAssertAsync(world, orderId, shouldSucceed: true);
    }

    [Fact]
    public async Task APerSquareMetreBand_ScalesByTheVerifiedBsa()
    {
        var world = await BuildWorldAsync();

        // 40–50 mg/m² against a 1.9 m² patient is an allowed 76–95 mg; the order puts in 80.
        var versionId = await PublishProtocolAsync(
            world, minimumDose: 40m, maximumDose: 50m, basis: OncologyDoseBasis.PerSquareMetre);

        var orderId = await RequestBatchAsync(world, quantity: 100m);
        await RecordBsaAsync(world, orderId, 1.9m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        Assert.True(placed.IsSuccess);

        var check = Assert.Single(placed.Value);
        Assert.Equal(OncologyDoseVerdict.WithinBand, check.Verdict);
        Assert.Equal(76m, check.AllowedMinimum);
        Assert.Equal(95m, check.AllowedMaximum);
    }

    /// <summary>Comparing two numbers in different units is how a tenfold error passes a check.</summary>
    [Fact]
    public async Task ABandStatedInADifferentUnit_IsReportedRatherThanJudged()
    {
        var world = await BuildWorldAsync();

        var otherUnit = UnitOfMeasure.Create("GRAM", "Gram");
        _fixture.DbContext.UnitsOfMeasure.Add(otherUnit);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 90m, unitId: otherUnit.Id);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        Assert.True(placed.IsSuccess);

        var check = Assert.Single(placed.Value);
        Assert.Equal(OncologyDoseVerdict.CannotEvaluate, check.Verdict);
        Assert.Contains("different units", check.Explanation);
    }

    // ---- The deviation ---------------------------------------------------------------------------

    [Fact]
    public async Task AnOffProtocolDose_NeedsBothACodedReasonAndASecondPharmacist()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 70m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        var checkId = Assert.Single(placed.Value).Id;
        _fixture.DbContext.ChangeTracker.Clear();

        // The reason alone is not enough.
        var reason = await Deviations().Handle(
            new RecordDoseDeviationCommand(checkId, world.DeviationReasonId, "Dose escalation per tumour board."),
            CancellationToken.None);

        Assert.True(reason.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        await ReleaseAndAssertAsync(world, orderId, shouldSucceed: false, "CompoundedPreparation.OffProtocolDose");

        // Neither is the same person confirming their own decision.
        var selfCheck = await Deviations().Handle(new SecondCheckDoseDeviationCommand(checkId), CancellationToken.None);

        Assert.True(selfCheck.IsFailure);
        Assert.Equal("OncologyDoseBandCheck.SelfCheck", selfCheck.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        // A second pharmacist is.
        _currentUser.UserId = world.CheckerId;

        var secondCheck = await Deviations().Handle(new SecondCheckDoseDeviationCommand(checkId), CancellationToken.None);

        Assert.True(secondCheck.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        await ReleaseAndAssertAsync(world, orderId, shouldSucceed: true);
    }

    [Fact]
    public async Task ADoseInsideTheBand_CannotCarryADeviationReason()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 90m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var placed = await Place().Handle(
            new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);

        var checkId = Assert.Single(placed.Value).Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var reason = await Deviations().Handle(
            new RecordDoseDeviationCommand(checkId, world.DeviationReasonId, "Nothing to explain."), CancellationToken.None);

        Assert.True(reason.IsFailure);
        Assert.Equal("OncologyDoseBandCheck.NotOffProtocol", reason.FirstError.Code);
    }

    /// <summary>A reason given for yesterday's placement does not justify today's.</summary>
    [Fact]
    public async Task RePlacingTheOrder_ClearsThePreviousVerdictsAndTheirDeviations()
    {
        var world = await BuildWorldAsync();
        var versionId = await PublishProtocolAsync(world, minimumDose: 60m, maximumDose: 70m, secondDay: true);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var first = await Place().Handle(new PlaceOrderInProtocolCommand(orderId, versionId, 1, 1), CancellationToken.None);
        var checkId = Assert.Single(first.Value).Id;
        _fixture.DbContext.ChangeTracker.Clear();

        var reason = await Deviations().Handle(
            new RecordDoseDeviationCommand(checkId, world.DeviationReasonId, "Explained for day 1."), CancellationToken.None);

        Assert.True(reason.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await Place().Handle(new PlaceOrderInProtocolCommand(orderId, versionId, 1, 8), CancellationToken.None);

        Assert.True(second.IsSuccess);

        var check = Assert.Single(second.Value);
        Assert.NotEqual(checkId, check.Id);
        Assert.Null(check.OverrideReasonItemId);
        Assert.False(check.IsResolved);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(1, await _fixture.DbContext.OncologyDoseBandChecks.AsNoTracking().CountAsync(c => c.CompoundingOrderId == orderId));
    }

    /// <summary>
    /// The permissive default. Most compounding is not chemotherapy, and this gate must never become
    /// a reason a nutrition bag cannot be released.
    /// </summary>
    [Fact]
    public async Task AnOrderInNoRegimenAtAll_ReleasesExactlyAsItDidBefore()
    {
        var world = await BuildWorldAsync();
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        await ReleaseAndAssertAsync(world, orderId, shouldSucceed: true);
    }

    // ---- World -----------------------------------------------------------------------------------

    private static OncologyDoseBandInput Band(
        World world, decimal planned, decimal? minimum, decimal? maximum,
        OncologyDoseBasis basis = OncologyDoseBasis.FlatDose, Guid? conceptId = null, Guid? unitId = null) =>
        new(conceptId ?? world.ConceptId, basis, planned, minimum, maximum, unitId ?? world.UnitId);

    private async Task<Guid> PublishProtocolAsync(
        World world,
        decimal minimumDose,
        decimal maximumDose,
        OncologyDoseBasis basis = OncologyDoseBasis.FlatDose,
        Guid? conceptId = null,
        Guid? unitId = null,
        bool secondDay = false)
    {
        var days = new List<OncologyProtocolDayInput>
        {
            new(1, "Day 1", [Band(world, minimumDose, minimumDose, maximumDose, basis, conceptId, unitId)]),
        };

        if (secondDay)
            days.Add(new OncologyProtocolDayInput(8, "Day 8", [Band(world, minimumDose, minimumDose, maximumDose, basis, conceptId, unitId)]));

        var version = await SaveProtocolVersion().Handle(
            new SaveOncologyProtocolVersionCommand(world.ProtocolId, null, 21, 6, "Tumour board, June 2026", null, days),
            CancellationToken.None);

        Assert.True(version.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var published = await ProtocolLifecycle().Handle(
            new PublishOncologyProtocolVersionCommand(version.Value), CancellationToken.None);

        Assert.True(published.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return version.Value;
    }

    private async Task<Guid> RequestBatchAsync(World world, decimal quantity)
    {
        var result = await CreateOrder().Handle(
            new CreateCompoundingOrderCommand(world.VersionId, world.LocationId, quantity), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task RecordBsaAsync(World world, Guid orderId, decimal bsa)
    {
        // The entity refuses a body surface area that does not name the governed formula that
        // produced it -- the system never computes one (spec §35). The band check consumes a verified
        // number; it does not manufacture one.
        var result = await RecordParameters().Handle(
            new RecordPreparationParametersCommand(orderId, 175m, 70m, _clock.UtcNow, null, bsa, world.BsaFormulaId, []),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task ReleaseAndAssertAsync(World world, Guid orderId, bool shouldSucceed, string? expectedError = null)
    {
        var preparer = _currentUser.UserId;
        _currentUser.UserId = world.PreparerId;

        var recorded = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(recorded.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = world.CheckerId;

        var released = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(recorded.Value), CancellationToken.None);

        if (shouldSucceed)
        {
            Assert.True(released.IsSuccess);
        }
        else
        {
            Assert.True(released.IsFailure);

            if (expectedError is not null)
                Assert.Equal(expectedError, released.FirstError.Code);
        }

        _fixture.DbContext.ChangeTracker.Clear();
        _currentUser.UserId = preparer;
    }

    private async Task<World> BuildWorldAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var deviationCatalog = ClinicalCatalog.Create(
            "oncology-dose-deviation", "Oncology Dose Deviation Reasons", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(deviationCatalog);

        var deviationReason = ClinicalCatalogItem.Create(deviationCatalog.Id, "TOXICITY", "Dose reduced for toxicity");
        _fixture.DbContext.ClinicalCatalogItems.Add(deviationReason);

        var bsaCatalog = ClinicalCatalog.Create("bsa-formula", "Body Surface Area Formulas", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(bsaCatalog);

        var bsaFormula = ClinicalCatalogItem.Create(bsaCatalog.Id, "DUBOIS", "Du Bois and Du Bois");
        _fixture.DbContext.ClinicalCatalogItems.Add(bsaFormula);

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
            "IV", "IV Room", PharmacyServiceType.Inpatient, warehouse.Id, allowsHazardous: true, allowsCompounding: true);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("CYCLO", "Cyclophosphamide 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "CYCLO-A", "Cyclophosphamide 500 mg vial", item.Id, 1m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 5000m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var formula = await SaveFormula().Handle(
            new SaveFormulaCommand(null, "IV-CYCLO", "Cyclophosphamide infusion", null, CompoundingType.IvAdmixture, null, null),
            CancellationToken.None);

        Assert.True(formula.IsSuccess);

        // 80 units of the cytotoxic per 100 of yield, so a 100-unit batch puts in exactly 80 --
        // the number every band in these tests is written against.
        var version = await SaveVersion().Handle(
            new SaveFormulaVersionCommand(
                formula.Value, null, "Reconstitute and add to the bag.", 100m, null,
                null, null, 24, null, null, [new FormulaIngredientInput(concept.Id, 80m, UnitOfMeasureId: item.BaseUomId)]),
            CancellationToken.None);

        Assert.True(version.IsSuccess);

        var published = await VersionLifecycle().Handle(
            new PublishFormulaVersionCommand(version.Value), CancellationToken.None);

        Assert.True(published.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var protocol = await SaveProtocol().Handle(
            new SaveOncologyProtocolCommand(null, "AC", "Doxorubicin + cyclophosphamide"), CancellationToken.None);

        Assert.True(protocol.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            protocol.Value, version.Value, concept.Id, product.Id, location.Id, lot.Id,
            item.BaseUomId, catalogs.DoseFormId, catalogs.RouteId,
            preparer.Id, checker.Id, deviationReason.Id, bsaFormula.Id);
    }

    private sealed record World(
        Guid ProtocolId,
        Guid VersionId,
        Guid ConceptId,
        Guid ProductId,
        Guid LocationId,
        Guid LotId,
        Guid UnitId,
        Guid DoseFormId,
        Guid RouteId,
        Guid PreparerId,
        Guid CheckerId,
        Guid DeviationReasonId,
        Guid BsaFormulaId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
