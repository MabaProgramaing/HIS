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
/// The compounding path end to end (spec §33, §34): publish a recipe, request a batch, record what
/// was actually consumed from Inventory, and release it only on an independent second check.
/// </summary>
public class CompoundingPipelineTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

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

    [Fact]
    public async Task RecordPreparation_ConsumesTheIngredientLotsAndLeavesTheBatchAwaitingCheck()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var result = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var preparation = await _fixture.DbContext.CompoundedPreparations.AsNoTracking()
            .FirstAsync(p => p.Id == result.Value);

        Assert.Equal(PreparationStatus.AwaitingCheck, preparation.Status);
        Assert.Equal(_clock.UtcNow.AddHours(24), preparation.BeyondUseDate);

        var use = await _fixture.DbContext.CompoundingIngredientUses.AsNoTracking()
            .FirstAsync(u => u.CompoundedPreparationId == preparation.Id);

        Assert.NotNull(use.InventoryTransactionId);
        Assert.Equal("LOT-A", use.LotNumber);
        Assert.Equal(10m, use.PlannedQuantity);

        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None);
        Assert.Equal(490m, available);

        var order = await _fixture.DbContext.CompoundingOrders.AsNoTracking().FirstAsync(o => o.Id == orderId);
        Assert.Equal(CompoundingOrderStatus.InPreparation, order.Status);
    }

    [Fact]
    public async Task RecordPreparation_WithoutEnoughIngredientStock_CommitsNothing()
    {
        var world = await BuildWorldAsync(onHandQuantity: 5m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var result = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Stock.InsufficientStock", result.FirstError.Code);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.False(await _fixture.DbContext.CompoundedPreparations.AsNoTracking().AnyAsync());
    }

    [Fact]
    public async Task RecordPreparation_MissingAFormulaIngredient_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m, secondIngredient: true);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var result = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompoundedPreparation.MissingIngredient", result.FirstError.Code);
    }

    [Fact]
    public async Task RecordPreparation_OutsideTheYieldTolerance_IsRefusedUntilAcknowledged()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m, yieldTolerancePercent: 5m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var refused = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 70m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("CompoundedPreparation.YieldOutOfTolerance", refused.FirstError.Code);

        var acknowledged = await RecordPreparation().Handle(
            new RecordPreparationCommand(
                orderId, 70m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)],
                YieldVarianceAcknowledged: true),
            CancellationToken.None);

        Assert.True(acknowledged.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var preparation = await _fixture.DbContext.CompoundedPreparations.AsNoTracking()
            .FirstAsync(p => p.Id == acknowledged.Value);

        Assert.Equal(-30m, preparation.YieldVariance);
    }

    [Fact]
    public async Task Release_ByThePreparer_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(prepared.Value), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompoundedPreparation.SelfCheck", result.FirstError.Code);
    }

    [Fact]
    public async Task Release_BySecondPharmacist_CompletesTheCompoundingOrder()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new ReleasePreparationCommand(prepared.Value), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var preparation = await _fixture.DbContext.CompoundedPreparations.AsNoTracking()
            .FirstAsync(p => p.Id == prepared.Value);
        Assert.Equal(PreparationStatus.Released, preparation.Status);

        var order = await _fixture.DbContext.CompoundingOrders.AsNoTracking().FirstAsync(o => o.Id == orderId);
        Assert.Equal(CompoundingOrderStatus.Completed, order.Status);
    }

    [Fact]
    public async Task Reject_ReturnsTheOrderToTheQueueAndKeepsTheFailedBatch()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m);
        var orderId = await RequestBatchAsync(world, quantity: 100m);

        var prepared = await RecordPreparation().Handle(
            new RecordPreparationCommand(orderId, 100m, [new PreparationIngredientInput(world.ProductId, 10m, world.LotId)]),
            CancellationToken.None);

        _currentUser.UserId = world.CheckerId;

        var result = await PreparationLifecycle().Handle(
            new RejectPreparationCommand(prepared.Value, world.RejectionReasonId, "Particulate matter visible."),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var preparation = await _fixture.DbContext.CompoundedPreparations.AsNoTracking()
            .FirstAsync(p => p.Id == prepared.Value);
        Assert.Equal(PreparationStatus.Rejected, preparation.Status);

        var order = await _fixture.DbContext.CompoundingOrders.AsNoTracking().FirstAsync(o => o.Id == orderId);
        Assert.Equal(CompoundingOrderStatus.Requested, order.Status);
    }

    [Fact]
    public async Task CreateOrder_AgainstADraftVersion_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m, publishVersion: false);

        var result = await CreateOrder().Handle(
            new CreateCompoundingOrderCommand(world.VersionId, world.LocationId, 100m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompoundingOrder.VersionNotProducible", result.FirstError.Code);
    }

    [Fact]
    public async Task CreateOrder_AtALocationThatDoesNotCompound_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m, allowsCompounding: false);

        var result = await CreateOrder().Handle(
            new CreateCompoundingOrderCommand(world.VersionId, world.LocationId, 100m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompoundingOrder.LocationNotAuthorized", result.FirstError.Code);
    }

    [Fact]
    public async Task SaveVersion_AfterPublishing_IsRefused()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m);

        var result = await SaveVersion().Handle(
            new SaveFormulaVersionCommand(
                world.FormulaId, world.VersionId, "Rewritten procedure.", 100m, null, null, null, null, null, null,
                [new FormulaIngredientInput(world.ConceptId, 10m)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("CompoundingFormulaVersion.Immutable", result.FirstError.Code);
    }

    [Fact]
    public async Task PublishVersion_RetiresThePreviousPublishedOne()
    {
        var world = await BuildWorldAsync(onHandQuantity: 500m);

        var second = await SaveVersion().Handle(
            new SaveFormulaVersionCommand(
                world.FormulaId, null, "Revised procedure.", 100m, null, null, null, 24, null, null,
                [new FormulaIngredientInput(world.ConceptId, 12m)]),
            CancellationToken.None);

        var published = await VersionLifecycle().Handle(
            new PublishFormulaVersionCommand(second.Value), CancellationToken.None);

        Assert.True(published.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var versions = await _fixture.DbContext.CompoundingFormulaVersions.AsNoTracking()
            .Where(v => v.CompoundingFormulaId == world.FormulaId)
            .ToListAsync();

        Assert.Equal(FormulaVersionStatus.Retired, versions.Single(v => v.Version == 1).Status);
        Assert.Equal(FormulaVersionStatus.Published, versions.Single(v => v.Version == 2).Status);
    }

    private async Task<Guid> RequestBatchAsync(World world, decimal quantity)
    {
        var result = await CreateOrder().Handle(
            new CreateCompoundingOrderCommand(world.VersionId, world.LocationId, quantity), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task<World> BuildWorldAsync(
        decimal onHandQuantity,
        bool publishVersion = true,
        bool allowsCompounding = true,
        bool secondIngredient = false,
        decimal? yieldTolerancePercent = null)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var rejectionCatalog = ClinicalCatalog.Create(
            "reason-preparation-rejection", "Preparation Rejection Reasons", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(rejectionCatalog);

        var rejectionReason = ClinicalCatalogItem.Create(rejectionCatalog.Id, "CONTAMINATION", "Suspected contamination");
        _fixture.DbContext.ClinicalCatalogItems.Add(rejectionReason);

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
            "IV", "IV Room", PharmacyServiceType.Inpatient, warehouse.Id, allowsCompounding: allowsCompounding);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("SOD-CL", "Sodium chloride 0.9%", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var secondConcept = MedicationConcept.Create("VANC", "Vancomycin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        if (secondIngredient)
            _fixture.DbContext.MedicationConcepts.Add(secondConcept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "NACL-A", "Saline 0.9%", item.Id, 1m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, onHandQuantity));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var formula = await SaveFormula().Handle(
            new SaveFormulaCommand(null, "IV-NACL", "Sodium chloride infusion", null, CompoundingType.IvAdmixture, null, null),
            CancellationToken.None);

        Assert.True(formula.IsSuccess);

        var ingredients = new List<FormulaIngredientInput> { new(concept.Id, 10m, IsBaseSolution: true) };
        if (secondIngredient)
            ingredients.Add(new FormulaIngredientInput(secondConcept.Id, 2m));

        var version = await SaveVersion().Handle(
            new SaveFormulaVersionCommand(
                formula.Value, null, "Add the drug to the bag and mix.", 100m, yieldTolerancePercent,
                null, null, 24, null, null, ingredients),
            CancellationToken.None);

        Assert.True(version.IsSuccess);

        if (publishVersion)
        {
            var published = await VersionLifecycle().Handle(
                new PublishFormulaVersionCommand(version.Value), CancellationToken.None);

            Assert.True(published.IsSuccess);
        }

        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            formula.Value, version.Value, concept.Id, product.Id, item.Id, warehouse.Id, location.Id, lot.Id,
            checker.Id, rejectionReason.Id);
    }

    private sealed record World(
        Guid FormulaId,
        Guid VersionId,
        Guid ConceptId,
        Guid ProductId,
        Guid ItemId,
        Guid WarehouseId,
        Guid LocationId,
        Guid LotId,
        Guid CheckerId,
        Guid RejectionReasonId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
