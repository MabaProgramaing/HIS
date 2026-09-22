using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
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
/// HIS-080 (spec §37): an Inventory temperature excursion raises a pharmacist's work item naming the
/// refrigerated lots that were in the fridge and how many dispenses of them already went out. Those
/// lots stop being dispensable until somebody judges them; releasing makes them usable again, and
/// condemning them asks Inventory to hold the stock. Handing a refrigerated medicine to an outpatient
/// records how it was packed, how long it was out, and that the patient was counselled.
/// </summary>
public class ColdChainTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() =>
        new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private TemperatureExcursionColdChainProjector Projector() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, NullLogger<TemperatureExcursionColdChainProjector>.Instance);

    private RecordColdChainDecisionCommandHandler Decide() =>
        new(
            _fixture.DbContext, Gateway(), _fixture.UnitOfWork, _currentUser, _clock,
            NullLogger<RecordColdChainDecisionCommandHandler>.Instance);

    private RecordColdChainHandoffCommandHandler Handoff() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private LotSelectionService LotSelection() =>
        new(
            _fixture.DbContext,
            new PharmacyUnitConversionService(_fixture.DbContext),
            new LotSelectionPolicyResolver(_fixture.DbContext),
            new PharmaceuticalAcceptanceGate(_fixture.DbContext),
            new ColdChainGate(_fixture.DbContext),
            _clock);

    private ColdChainReviewsQueryHandler Reviews() => new(_fixture.DbContext);

    [Fact]
    public async Task AnExcursion_RaisesAReviewNamingTheRefrigeratedLots_AndWhatWentOutDuringIt()
    {
        var world = await BuildWorldAsync();

        await RecordExcursionAsync(world);

        var result = await Reviews().Handle(new ColdChainReviewsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var review = Assert.Single(result.Value);

        Assert.Equal(ColdChainDecision.Pending, review.Decision);
        Assert.Equal("EXC-1", review.ExcursionNumber);
        Assert.Equal(11.5m, review.PeakTemperatureCelsius);

        // The fridge also held a non-refrigerated product; only the cold-chain lot is at risk.
        var lot = Assert.Single(review.Lots);

        Assert.Equal(world.FridgeLotId, lot.StockLotId);
        Assert.Equal(40m, lot.QuantityAtRisk);

        // Both vaccine dispenses count; the paracetamol one does not, because that lot was never at
        // risk. The date boundary itself is NOT exercised here: CreatedAt is stamped by the audit
        // interceptor with the real clock, so a seeded row cannot be placed before a clock-based
        // excursion start. What this proves is the per-lot filter, which is the part this code owns.
        Assert.Equal(2, lot.DispensesDuringExcursion);
        Assert.Equal(2, review.DispensesDuringExcursion);
    }

    [Fact]
    public async Task AnUnjudgedLot_IsNotDispensable()
    {
        var world = await BuildWorldAsync();
        await RecordExcursionAsync(world);

        var suggestions = await LotSelection().EvaluateAsync(world.FridgeProductId, world.LocationId, null, CancellationToken.None);

        Assert.True(suggestions.IsSuccess, suggestions.IsFailure ? suggestions.FirstError.Message : null);

        var lot = Assert.Single(suggestions.Value.Lots);

        Assert.False(lot.IsEligible);
        Assert.Equal(LotBlockReason.ColdChainExcursion, lot.BlockReason);
        Assert.Null(suggestions.Value.SuggestedStockLotId);
    }

    [Fact]
    public async Task ReleasingTheStock_MakesItDispensableAgain()
    {
        var world = await BuildWorldAsync();
        await RecordExcursionAsync(world);

        var review = await _fixture.DbContext.ColdChainReviews.AsNoTracking().SingleAsync();

        var result = await Decide().Handle(
            new RecordColdChainDecisionCommand(review.Id, ColdChainDecision.Released, "Within the manufacturer's 12-hour excursion allowance."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var suggestions = await LotSelection().EvaluateAsync(world.FridgeProductId, world.LocationId, null, CancellationToken.None);
        var lot = Assert.Single(suggestions.Value.Lots);

        Assert.True(lot.IsEligible);
        Assert.Equal(LotBlockReason.None, lot.BlockReason);
    }

    [Fact]
    public async Task CondemningTheStock_QuarantinesItAndKeepsItOutOfDispensing()
    {
        var world = await BuildWorldAsync();
        await RecordExcursionAsync(world);

        var review = await _fixture.DbContext.ColdChainReviews.AsNoTracking().SingleAsync();

        var result = await Decide().Handle(
            new RecordColdChainDecisionCommand(review.Id, ColdChainDecision.Destroyed, "Peak 11.5 C for four hours; outside the stability data."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var quarantined = await _fixture.DbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == world.FridgeItemId && b.StockStatus == StockStatus.Quarantine)
            .SumAsync(b => b.QuantityOnHand);

        Assert.Equal(40m, quarantined);

        var decided = await _fixture.DbContext.ColdChainReviews.AsNoTracking().Include(r => r.Lots).SingleAsync();

        Assert.Equal(ColdChainDecision.Destroyed, decided.Decision);
        Assert.NotNull(Assert.Single(decided.Lots).QuarantineTransactionId);
    }

    [Fact]
    public async Task CondemningWithoutAnAssessment_IsRefused()
    {
        var world = await BuildWorldAsync();
        await RecordExcursionAsync(world);

        var review = await _fixture.DbContext.ColdChainReviews.AsNoTracking().SingleAsync();

        var result = await Decide().Handle(
            new RecordColdChainDecisionCommand(review.Id, ColdChainDecision.Quarantined), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ColdChain.Invalid", result.FirstError.Code);

        var untouched = await _fixture.DbContext.ColdChainReviews.AsNoTracking().SingleAsync();

        Assert.Equal(ColdChainDecision.Pending, untouched.Decision);
    }

    [Fact]
    public async Task ASecondDecision_IsRefused()
    {
        var world = await BuildWorldAsync();
        await RecordExcursionAsync(world);

        var review = await _fixture.DbContext.ColdChainReviews.AsNoTracking().SingleAsync();

        await Decide().Handle(
            new RecordColdChainDecisionCommand(review.Id, ColdChainDecision.Released, "Within allowance."), CancellationToken.None);

        var second = await Decide().Handle(
            new RecordColdChainDecisionCommand(review.Id, ColdChainDecision.Destroyed, "Changed my mind."), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("ColdChain.AlreadyDecided", second.FirstError.Code);
    }

    [Fact]
    public async Task ARedeliveredExcursionEvent_DoesNotRaiseASecondReview()
    {
        var world = await BuildWorldAsync();

        await RecordExcursionAsync(world);
        await RecordExcursionAsync(world);

        Assert.Single(await _fixture.DbContext.ColdChainReviews.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task AnOutpatientRefrigeratedDispense_NeedsAHandoff_AndRecordsTheTransitAllowance()
    {
        var world = await BuildWorldAsync();

        var required = await ColdChainRules.RequiresHandoffAsync(
            _fixture.DbContext, world.LocationId, [world.FridgeProductId], CancellationToken.None);

        Assert.True(required);

        // The same product from an inpatient pharmacy stays inside the hospital's chain.
        var inpatient = await ColdChainRules.RequiresHandoffAsync(
            _fixture.DbContext, world.InpatientLocationId, [world.FridgeProductId], CancellationToken.None);

        Assert.False(inpatient);

        var result = await Handoff().Handle(
            new RecordColdChainHandoffCommand(
                world.DispenseDuringExcursionId, ColdChainPackaging.InsulatedBagWithGelPack,
                MinutesOutOfStorage: 25, CounselingProvided: true, "Gel pack conditioned; patient lives 20 minutes away."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var handoff = await _fixture.DbContext.ColdChainHandoffs.AsNoTracking().SingleAsync();

        Assert.Equal(ColdChainPackaging.InsulatedBagWithGelPack, handoff.Packaging);
        Assert.Equal(25, handoff.MinutesOutOfStorage);
        // Taken from the medication, not from the person typing.
        Assert.Equal(120, handoff.MaxTransitMinutes);
        Assert.False(handoff.ExceedsTransitAllowance);
        Assert.Equal(_currentUser.UserId, handoff.HandedOverByUserId);

        var twice = await Handoff().Handle(
            new RecordColdChainHandoffCommand(
                world.DispenseDuringExcursionId, ColdChainPackaging.ValidatedShipper, 10, true),
            CancellationToken.None);

        Assert.True(twice.IsFailure);
        Assert.Equal("ColdChain.HandoffAlreadyRecorded", twice.FirstError.Code);
    }

    [Fact]
    public async Task AHandoffBeyondTheTransitAllowance_IsRecordedAsSuch()
    {
        var world = await BuildWorldAsync();

        var result = await Handoff().Handle(
            new RecordColdChainHandoffCommand(
                world.DispenseDuringExcursionId, ColdChainPackaging.NoneShortTransit,
                MinutesOutOfStorage: 150, CounselingProvided: true, "Patient declined a cool bag."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var handoff = await _fixture.DbContext.ColdChainHandoffs.AsNoTracking().SingleAsync();

        Assert.True(handoff.ExceedsTransitAllowance);
    }

    [Fact]
    public async Task AHandoffWithoutCounseling_IsRefused()
    {
        var world = await BuildWorldAsync();

        var result = await Handoff().Handle(
            new RecordColdChainHandoffCommand(
                world.DispenseDuringExcursionId, ColdChainPackaging.InsulatedBagWithGelPack, 20, CounselingProvided: false),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ColdChain.CounselingRequired", result.FirstError.Code);
        Assert.Empty(await _fixture.DbContext.ColdChainHandoffs.AsNoTracking().ToListAsync());
    }

    private sealed record World(
        Guid LocationId,
        Guid InpatientLocationId,
        Guid WarehouseId,
        Guid FridgeLocationId,
        Guid FridgeProductId,
        Guid FridgeItemId,
        Guid FridgeLotId,
        Guid AmbientItemId,
        Guid ExcursionId,
        Guid DispenseBeforeExcursionId,
        Guid DispenseDuringExcursionId);

    /// <summary>
    /// One outpatient pharmacy and one inpatient pharmacy sharing a warehouse whose fridge holds a
    /// refrigerated vaccine (40 units) beside an ambient product. Two dispenses of the vaccine exist:
    /// one before the excursion started and one after.
    /// </summary>
    private async Task<World> BuildWorldAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);
        await db.SaveChangesAsync();

        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Visit", "Clinic", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-A", "Outpatient pharmacy");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var fridge = WarehouseLocation.Create(warehouse.Id, "FRIDGE-1", "Vaccine fridge");
        db.WarehouseLocations.Add(fridge);

        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var vial = UnitOfMeasure.Create("VIAL", "Vial");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(vial);
        await db.SaveChangesAsync();

        var outpatient = PharmacyLocation.Create("LOC-OP", "Outpatient", PharmacyServiceType.Outpatient, warehouse.Id);
        var inpatient = PharmacyLocation.Create("LOC-IP", "Inpatient", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.AddRange(outpatient, inpatient);

        var fridgeConcept = MedicationConcept.Create("VAC-1", "Influenza vaccine", catalogs.DoseFormId, catalogs.RouteId);
        fridgeConcept.Update(
            "Influenza vaccine", null, catalogs.DoseFormId, catalogs.RouteId, "0.5 mL",
            null, null, null, null,
            isControlled: false, controlledCategoryItemId: null, isHighAlert: false, lasaGroupItemId: null,
            antimicrobialLevel: AntimicrobialRestrictionLevel.NotAntimicrobial, isHazardous: false,
            requiresRefrigeration: true, storageConditionItemId: null,
            isPediatricApplicable: false, isNeonatalApplicable: false, pregnancyCategoryItemId: null,
            requiresRenalAdjustment: false, requiresHepaticAdjustment: false, dosingNotes: null,
            medicationDefinitionId: null, standardCode: null, codingSystem: null,
            effectiveFrom: null, effectiveTo: null);
        fridgeConcept.SetStorageRules(requiresLightProtection: true, requiresControlledAmbient: false, maxTransitMinutes: 120);

        var ambientConcept = MedicationConcept.Create("PARA-500", "Paracetamol 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.AddRange(fridgeConcept, ambientConcept);

        var fridgeItem = Item.Create("VAC-ITEM", "Influenza vaccine", category.Id, vial.Id, type: ItemType.Drug);
        var ambientItem = Item.Create("PARA-ITEM", "Paracetamol 500 mg", category.Id, vial.Id, type: ItemType.Drug);
        db.Items.AddRange(fridgeItem, ambientItem);
        await db.SaveChangesAsync();

        var fridgeProduct = MedicationProduct.Create(
            fridgeConcept.Id, "VAC-A", "Fluvax", fridgeItem.Id, 1m, dispensingUnitOfMeasureId: vial.Id, isPreferred: true);
        var ambientProduct = MedicationProduct.Create(
            ambientConcept.Id, "PARA-A", "Panadol", ambientItem.Id, 1m, dispensingUnitOfMeasureId: vial.Id, isPreferred: true);
        db.MedicationProducts.AddRange(fridgeProduct, ambientProduct);

        var fridgeLot = StockLot.Create(fridgeItem.Id, "LOT-VAC", new DateOnly(2027, 3, 31));
        var ambientLot = StockLot.Create(ambientItem.Id, "LOT-PARA", new DateOnly(2027, 6, 30));
        db.StockLots.AddRange(fridgeLot, ambientLot);
        await db.SaveChangesAsync();

        db.StockBalances.Add(StockBalance.Create(fridgeItem.Id, warehouse.Id, fridge.Id, fridgeLot.Id, StockStatus.Available, 40m));
        db.StockBalances.Add(StockBalance.Create(ambientItem.Id, warehouse.Id, fridge.Id, ambientLot.Id, StockStatus.Available, 100m));

        var excursion = TemperatureExcursion.Open(
            _ => "EXC-1", warehouse.Id, fridge.Id, _clock.UtcNow.AddHours(-4), 11.5m, 2m, 8m);
        db.TemperatureExcursions.Add(excursion);
        await db.SaveChangesAsync();

        // A dispense points at a real pharmacy order, which points at a real medication order.
        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Influenza vaccine", "0.5 mL", MedicationRoute.IM, "Once",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Influenza vaccine", MedicationRoute.IM,
            new DateOnly(2026, 6, 1), _clock.UtcNow, fridgeConcept.Id, requestedQuantity: 2m);
        order.AssignToLocation(outpatient.Id);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();

        // Two dispenses of the vaccine lot, and one of the ambient product that shares the fridge --
        // the latter must not appear on the review at all.
        var before = await SeedDispenseAsync(order.Id, outpatient.Id, patient.Id, encounter.Id, pharmacist.Id, fridgeConcept.Id, fridgeProduct.Id, fridgeItem.Id, fridgeLot.Id, "DSP-1");
        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var during = await SeedDispenseAsync(order.Id, outpatient.Id, patient.Id, encounter.Id, pharmacist.Id, fridgeConcept.Id, fridgeProduct.Id, fridgeItem.Id, fridgeLot.Id, "DSP-2");
        await SeedDispenseAsync(order.Id, outpatient.Id, patient.Id, encounter.Id, pharmacist.Id, ambientConcept.Id, ambientProduct.Id, ambientItem.Id, ambientLot.Id, "DSP-AMBIENT");

        db.ChangeTracker.Clear();

        return new World(
            outpatient.Id, inpatient.Id, warehouse.Id, fridge.Id, fridgeProduct.Id, fridgeItem.Id,
            fridgeLot.Id, ambientItem.Id, excursion.Id, before, during);
    }

    /// <summary>
    /// A finalized dispense of one lot. The audit interceptor stamps CreatedAt with the real clock,
    /// so "before" and "during" are distinguished by the excursion's start being four hours back.
    /// </summary>
    private async Task<Guid> SeedDispenseAsync(
        Guid pharmacyOrderId, Guid locationId, Guid patientId, Guid encounterId, Guid userId,
        Guid conceptId, Guid productId, Guid itemId, Guid lotId, string number)
    {
        var db = _fixture.DbContext;

        var dispense = Dispense.Create(number, pharmacyOrderId, patientId, encounterId, locationId, userId);
        dispense.BeginStockCommit(_clock.UtcNow);
        dispense.CompleteStockCommit(_clock.UtcNow, isComplete: true);

        db.Dispenses.Add(dispense);
        await db.SaveChangesAsync();

        var line = DispenseLine.Create(dispense.Id, conceptId, productId, itemId, 1m, lotId);

        // This fixture writes the line straight to the table instead of going through the dispense
        // pipeline, so it has to write the lot allocation too (HIS-106): exposure is read from the
        // allocations, and a line without one is a dose that never happened as far as a recall or a
        // cold-chain review is concerned. Real rows written before HIS-106 get theirs from the
        // migration's backfill.
        line.AllocateLots([new LotShare(lotId, 1m, 1, null, null)]);

        db.DispenseLines.Add(line);
        db.DispenseLineLotAllocations.AddRange(line.Allocations);
        await db.SaveChangesAsync();

        return dispense.Id;
    }

    private async Task RecordExcursionAsync(World world)
    {
        var message = new IntegrationEvent(
            Guid.NewGuid(),
            InventoryEventTypes.TemperatureExcursionDetected,
            1,
            _clock.UtcNow,
            "TemperatureExcursion",
            world.ExcursionId,
            Guid.NewGuid(),
            new Dictionary<string, string> { ["excursionId"] = world.ExcursionId.ToString() });

        await Projector().Handle(new IntegrationEventNotification(message), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
