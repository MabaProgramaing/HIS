using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Replenishment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-076 (spec §11): the pharmacy works out what it needs from its own dispensing velocity and
/// Inventory's planning parameters, rounds the ask to whole packs, and one click turns the selected
/// rows into a department requisition whose lines carry the pharmaceutical constraints. Running the
/// calculation twice in a day must not produce two opinions, and a row already requisitioned must
/// not be rewritten by a later run.
/// </summary>
public class PharmacyReplenishmentRecommendationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private GenerateReplenishmentRecommendationsCommandHandler GenerateHandler() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _clock);

    private ReplenishmentRecommendationQueryHandler QueryHandler() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _clock);

    private CreateRequisitionFromRecommendationsCommandHandler RequisitionHandler() =>
        new(
            _fixture.DbContext,
            new InventoryStockGateway(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator),
            _fixture.UnitOfWork,
            _currentUser,
            _clock);

    [Fact]
    public async Task Recommendation_RestoresPar_PlusLeadTimeDemand_RoundedUpToWholePacks()
    {
        var world = await BuildWorldAsync();

        // Par 200, reorder point 120, 60 on hand and 10 of that reserved: available 50, under the
        // reorder point. 150 dispensing units went out over the window -> 5/day; a 4-day lead time
        // adds 20. 200 + 20 - 50 = 170, which in boxes of 20 is 180.
        var result = await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        Assert.Equal(1, result.Value);

        var recommendation = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().SingleAsync();

        Assert.Equal(5m, recommendation.AverageDailyDispensed);
        Assert.Equal(4, recommendation.LeadTimeDays);
        Assert.Equal(170m, recommendation.RawSuggestedQuantity);
        Assert.Equal(180m, recommendation.SuggestedQuantity);
        Assert.Equal(10m, recommendation.CoverDays);
        Assert.Equal(120m, recommendation.ReorderPoint);
        Assert.Equal(200m, recommendation.ParQuantity);
    }

    [Fact]
    public async Task Recommendation_AboveTheReorderPoint_IsNotMade()
    {
        var world = await BuildWorldAsync(onHand: 500m, reserved: 0m);

        var result = await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);
        Assert.Empty(await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task RunningTheCalculationTwiceInADay_UpdatesTheSameRow()
    {
        var world = await BuildWorldAsync();

        await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        var first = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().SingleAsync();

        // Someone received 20 units mid-morning; the second run should revise that row, not add one.
        var balance = await _fixture.DbContext.StockBalances.FirstAsync(b => b.StockStatus == StockStatus.Available);
        balance.Adjust(20m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _clock.UtcNow = _clock.UtcNow.AddHours(3);

        await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        var rows = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().ToListAsync();

        var only = Assert.Single(rows);
        Assert.Equal(first.Id, only.Id);
        Assert.Equal(80m, only.QuantityOnHand);
        Assert.Equal(160m, only.SuggestedQuantity);
    }

    [Fact]
    public async Task Requisition_CarriesTheConstraints_AndLinksTheRecommendationBack()
    {
        var world = await BuildWorldAsync();
        await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        var recommendation = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().SingleAsync();

        Assert.Equal(SubstitutionAcceptability.SameGroupOnly, recommendation.SubstitutionAcceptability);
        Assert.Equal(SupplyPriority.Critical, recommendation.Priority);
        Assert.Equal(world.ManufacturerId, recommendation.RequiredManufacturerId);
        Assert.True(recommendation.RequiresColdChain);

        var result = await RequisitionHandler().Handle(
            new CreateRequisitionFromRecommendationsCommand(world.LocationId, [recommendation.Id]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var requisition = await _fixture.DbContext.DepartmentRequisitions.AsNoTracking()
            .Include(r => r.Lines)
            .SingleAsync(r => r.Id == result.Value);

        Assert.Equal(world.PharmacyWarehouseId, requisition.RequestingWarehouseId);
        Assert.Equal(world.MainStoreId, requisition.SupplyingWarehouseId);
        Assert.Equal(DepartmentRequisitionStatus.Requested, requisition.Status);

        var line = Assert.Single(requisition.Lines);

        Assert.Equal(world.ItemId, line.ItemId);
        Assert.Equal(180m, line.RequestedQuantity);
        Assert.Equal(world.ManufacturerId, line.RequiredManufacturerId);
        Assert.Equal(world.DoseFormItemId, line.DoseFormItemId);
        Assert.Equal(world.StorageConditionItemId, line.StorageConditionItemId);
        Assert.True(line.RequiresColdChain);
        Assert.Equal(SubstitutionAcceptability.SameGroupOnly, line.SubstitutionAcceptability);
        Assert.Equal(SupplyPriority.Critical, line.Priority);

        var linked = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().SingleAsync();

        Assert.Equal(requisition.Id, linked.DepartmentRequisitionId);
        Assert.Equal(requisition.Number, linked.DepartmentRequisitionNumber);
        Assert.Equal(_currentUser.UserId, linked.RequestedByUserId);
    }

    [Fact]
    public async Task ARecommendationAlreadyRequisitioned_IsNeitherRecalculatedNorRequestedTwice()
    {
        var world = await BuildWorldAsync();
        await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        var recommendation = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().SingleAsync();

        await RequisitionHandler().Handle(
            new CreateRequisitionFromRecommendationsCommand(world.LocationId, [recommendation.Id]),
            CancellationToken.None);

        // The stock arrived: a later run would otherwise withdraw or rewrite the row that justified
        // the requisition.
        var balance = await _fixture.DbContext.StockBalances.FirstAsync(b => b.StockStatus == StockStatus.Available);
        balance.Adjust(400m);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        var after = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().SingleAsync();

        Assert.Equal(180m, after.SuggestedQuantity);
        Assert.Equal(60m, after.QuantityOnHand);

        var second = await RequisitionHandler().Handle(
            new CreateRequisitionFromRecommendationsCommand(world.LocationId, [recommendation.Id]),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("Replenishment.AlreadyRequested", second.FirstError.Code);
        Assert.Single(await _fixture.DbContext.DepartmentRequisitions.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Requisition_WithoutASupplyingStore_IsRefusedRatherThanGuessed()
    {
        var world = await BuildWorldAsync(configureSupplyingStore: false);
        await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        var recommendation = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().SingleAsync();

        var result = await RequisitionHandler().Handle(
            new CreateRequisitionFromRecommendationsCommand(world.LocationId, [recommendation.Id]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Replenishment.NoSupplyingWarehouse", result.FirstError.Code);
    }

    [Fact]
    public async Task Query_ShowsTheWorkingsAndHidesRequestedRowsUnlessAsked()
    {
        var world = await BuildWorldAsync();

        var result = await QueryHandler().Handle(
            new ReplenishmentRecommendationQuery(world.LocationId, Recalculate: true), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var row = Assert.Single(result.Value);

        Assert.Equal(50m, row.AvailableQuantity);
        Assert.Equal(5m, row.AverageDailyDispensed);
        Assert.Equal(10m, row.CoverDays);
        Assert.Equal(180m, row.SuggestedQuantity);
        Assert.Equal(9m, row.SuggestedPackages);
        Assert.Equal("Acme Pharma", row.RequiredManufacturerName);
        Assert.Equal("Tablet", row.DoseFormName);
        Assert.Equal(ShortageSeverity.Critical, row.ShortageSeverity);

        await RequisitionHandler().Handle(
            new CreateRequisitionFromRecommendationsCommand(world.LocationId, [row.Id]), CancellationToken.None);

        var hidden = await QueryHandler().Handle(new ReplenishmentRecommendationQuery(world.LocationId), CancellationToken.None);
        Assert.Empty(hidden.Value);

        var shown = await QueryHandler().Handle(
            new ReplenishmentRecommendationQuery(world.LocationId, IncludeRequested: true), CancellationToken.None);

        Assert.NotNull(Assert.Single(shown.Value).DepartmentRequisitionNumber);
    }

    [Fact]
    public async Task OpenRequisitionQuantity_IsNotAskedForTwice()
    {
        var world = await BuildWorldAsync();
        await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        var recommendation = await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking().SingleAsync();
        await RequisitionHandler().Handle(
            new CreateRequisitionFromRecommendationsCommand(world.LocationId, [recommendation.Id]), CancellationToken.None);

        // Tomorrow, with the 180 still in transit and nothing received, the ask is what is left after
        // counting what is already coming: 200 + 20 - 50 - 180 is negative, so there is nothing to ask.
        _clock.UtcNow = _clock.UtcNow.AddDays(1);

        var result = await GenerateHandler().Handle(new GenerateReplenishmentRecommendationsCommand(world.LocationId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value);

        var today = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime);
        Assert.Empty(await _fixture.DbContext.PharmacyReplenishmentRecommendations.AsNoTracking()
            .Where(r => r.RecommendationDate == today)
            .ToListAsync());
    }

    [Fact]
    public void PackRounding_NeverAsksForLessThanTheShortfall()
    {
        Assert.Equal(180m, PharmacyReplenishmentCalculator.RoundUpToPackage(170m, 20m));
        Assert.Equal(20m, PharmacyReplenishmentCalculator.RoundUpToPackage(1m, 20m));
        Assert.Equal(40m, PharmacyReplenishmentCalculator.RoundUpToPackage(40m, 20m));

        // A product that is not packed (loose units) is asked for exactly.
        Assert.Equal(17m, PharmacyReplenishmentCalculator.RoundUpToPackage(17m, 1m));
    }

    private sealed record World(
        Guid LocationId,
        Guid PharmacyWarehouseId,
        Guid MainStoreId,
        Guid ProductId,
        Guid ItemId,
        Guid ManufacturerId,
        Guid DoseFormItemId,
        Guid StorageConditionItemId);

    /// <summary>
    /// One pharmacy supplied by the main store, one refrigerated product of a controlled concept in
    /// boxes of 20, a par level of 120/200, a four-day lead time, 150 units dispensed over the window
    /// and a critical shortage on the concept.
    /// </summary>
    private async Task<World> BuildWorldAsync(
        decimal onHand = 60m,
        decimal reserved = 10m,
        bool configureSupplyingStore = true)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var storageCatalog = ClinicalCatalog.Create("storage-condition", "Storage Conditions", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(storageCatalog);
        await db.SaveChangesAsync();

        var fridge = ClinicalCatalogItem.Create(storageCatalog.Id, "FRIDGE", "Refrigerated 2-8C");
        var shortageReason = ClinicalCatalogItem.Create(storageCatalog.Id, "SUPPLY", "Manufacturing delay");
        db.ClinicalCatalogItems.AddRange(fridge, shortageReason);

        var pharmacyStore = Warehouse.Create("PH-A", "Outpatient pharmacy");
        var mainStore = Warehouse.Create("MAIN", "Main medical store");
        db.Warehouses.AddRange(pharmacyStore, mainStore);

        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var box = UnitOfMeasure.Create("BOX", "Box");
        var tablet = UnitOfMeasure.Create("TAB", "Tablet");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.AddRange(box, tablet);

        var manufacturer = Manufacturer.Create("ACME", "Acme Pharma");
        db.Manufacturers.Add(manufacturer);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("LOC-A", "Outpatient", PharmacyServiceType.Outpatient, pharmacyStore.Id);

        if (configureSupplyingStore)
            location.SetSupplyingWarehouse(mainStore.Id);

        db.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        concept.Update(
            "Amoxicillin 500 mg", null, catalogs.DoseFormId, catalogs.RouteId, "500 mg",
            null, null, null, null,
            isControlled: false, controlledCategoryItemId: null, isHighAlert: false, lasaGroupItemId: null,
            antimicrobialLevel: AntimicrobialRestrictionLevel.NotAntimicrobial, isHazardous: false,
            requiresRefrigeration: true, storageConditionItemId: fridge.Id,
            isPediatricApplicable: false, isNeonatalApplicable: false, pregnancyCategoryItemId: null,
            requiresRenalAdjustment: false, requiresHepaticAdjustment: false, dosingNotes: null,
            medicationDefinitionId: null, standardCode: null, codingSystem: null,
            effectiveFrom: null, effectiveTo: null);
        db.MedicationConcepts.Add(concept);

        var item = Item.Create("DRUG-BOX", "Amoxicillin 500 mg (box of 20)", category.Id, tablet.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(
            concept.Id, "AMOX-A", "Amoxil", item.Id, 20m, manufacturerId: manufacturer.Id,
            packageUnitOfMeasureId: box.Id, dispensingUnitOfMeasureId: tablet.Id, isPreferred: true);
        product.SetSupplyConstraints(SubstitutionAcceptability.SameGroupOnly, SupplyPriority.Routine);
        db.MedicationProducts.Add(product);

        var par = StockParLevel.Create(item.Id, pharmacyStore.Id, reorderPoint: 120m, parQuantity: 200m, safetyStock: 40m);
        db.StockParLevels.Add(par);

        var supplier = Supplier.Create("SUP", "Acme Distribution");
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync();

        var supplierItem = SupplierItem.Create(supplier.Id, item.Id, leadTimeDays: 4, isApproved: true, isPreferred: true);
        db.SupplierItems.Add(supplierItem);

        var shortage = MedicationShortage.Declare(
            concept.Id, ShortageSeverity.Critical, new DateOnly(2026, 5, 1), shortageReason.Id,
            pharmacist.Id, _clock.UtcNow);
        db.MedicationShortages.Add(shortage);

        var lot = StockLot.Create(item.Id, "LOT-1", new DateOnly(2027, 1, 31), manufacturerId: manufacturer.Id);
        db.StockLots.Add(lot);
        await db.SaveChangesAsync();

        Balance(item.Id, pharmacyStore.Id, lot.Id, StockStatus.Available, onHand);

        if (reserved > 0)
            Balance(item.Id, pharmacyStore.Id, lot.Id, StockStatus.Reserved, reserved);

        await db.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS", new DateOnly(2026, 6, 1),
            pharmacist.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, requestedQuantity: 150m);
        order.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();

        await SeedDispensingHistoryAsync(
            new DispensingContext(order.Id, patient.Id, encounter.Id, pharmacist.Id, location.Id, concept.Id, product.Id, item.Id));

        db.ChangeTracker.Clear();

        return new World(location.Id, pharmacyStore.Id, mainStore.Id, product.Id, item.Id, manufacturer.Id, catalogs.DoseFormId, fridge.Id);
    }

    private sealed record DispensingContext(
        Guid OrderId, Guid PatientId, Guid EncounterId, Guid PharmacistId,
        Guid LocationId, Guid ConceptId, Guid ProductId, Guid ItemId);

    /// <summary>150 dispensing units over the 30-day window: three finalized dispenses of 50.</summary>
    private async Task SeedDispensingHistoryAsync(DispensingContext context)
    {
        var db = _fixture.DbContext;

        for (var i = 0; i < 3; i++)
        {
            var dispense = Dispense.Create(
                $"DSP-{i}", context.OrderId, context.PatientId, context.EncounterId, context.LocationId, context.PharmacistId);

            dispense.BeginStockCommit(_clock.UtcNow);
            dispense.CompleteStockCommit(_clock.UtcNow, isComplete: true);

            db.Dispenses.Add(dispense);
            await db.SaveChangesAsync();

            db.DispenseLines.Add(DispenseLine.Create(dispense.Id, context.ConceptId, context.ProductId, context.ItemId, 50m));
            await db.SaveChangesAsync();
        }
    }

    private void Balance(Guid itemId, Guid warehouseId, Guid lotId, StockStatus status, decimal quantity)
    {
        _fixture.DbContext.StockBalances.Add(StockBalance.Create(itemId, warehouseId, null, lotId, status, quantity));
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
