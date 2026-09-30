using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-071 (spec §5.2): a product's package, dispensing and administration units convert exactly,
/// the Inventory item's own conversions win over the product's, and a dispense reaches the ledger
/// in the item's stock unit -- 20 tablets against a box of 10 issues 2 boxes.
/// </summary>
public class MedicationProductUnitConversionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private static readonly Guid Box = Guid.NewGuid();
    private static readonly Guid Tablet = Guid.NewGuid();
    private static readonly Guid Milligram = Guid.NewGuid();

    private PharmacyUnitConversionService Conversions() => new(_fixture.DbContext);

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext), new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock, Conversions(),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private SaveMedicationProductCommandHandler SaveHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    // ---- Pure conversion arithmetic ----------------------------------------------------------

    [Fact]
    public void Convert_WalksThePackageDispensingAdministrationLadder_BothWays()
    {
        var product = Product(unitsPerPackage: 10m, administrationUnitsPerDispensingUnit: 500m);
        var profile = PharmacyUnitConversionService.Build(product, stockUnitOfMeasureId: Box, itemConversions: []);
        var service = Conversions();

        Assert.Equal(2m, service.Convert(profile, 20m, Tablet, Box).Value);
        Assert.Equal(30m, service.Convert(profile, 3m, Box, Tablet).Value);
        Assert.Equal(10_000m, service.Convert(profile, 20m, Tablet, Milligram).Value);
        Assert.Equal(1m, service.Convert(profile, 5_000m, Milligram, Box).Value);
        Assert.Equal(7m, service.Convert(profile, 7m, Tablet, Tablet).Value);
    }

    [Fact]
    public void Convert_RoundTrips_WithoutDrift()
    {
        var product = Product(unitsPerPackage: 28m, administrationUnitsPerDispensingUnit: 250m);
        var profile = PharmacyUnitConversionService.Build(product, Box, []);
        var service = Conversions();

        var toMilligrams = service.Convert(profile, 3m, Box, Milligram).Value;
        var back = service.Convert(profile, toMilligrams, Milligram, Box).Value;

        Assert.Equal(21_000m, toMilligrams);
        Assert.Equal(3m, back);
    }

    [Fact]
    public void Convert_UsesTheInventoryItemsFactor_WhenTheItemDefinesTheSamePair()
    {
        // The product says 10 per box; Inventory says 12. Inventory is the stock unit's owner, so
        // the ledger gets 12 and the product's number is ignored (one source of truth).
        var product = Product(unitsPerPackage: 10m, administrationUnitsPerDispensingUnit: null);
        var profile = PharmacyUnitConversionService.Build(product, Box, [(Box, Tablet, 12m)]);

        Assert.Single(profile.Conversions);
        Assert.Equal(UnitConversionSource.Inventory, profile.Conversions[0].Source);
        Assert.Equal(24m, Conversions().ToDispensingUnits(profile, 2m, Box).Value);
        Assert.Equal(2m, Conversions().ToStockUnits(profile, 24m, Tablet).Value);
    }

    [Fact]
    public void Convert_ReportsAConfigurationGap_NotAGuess_WhenNoPathJoinsTheUnits()
    {
        var product = Product(unitsPerPackage: 10m, administrationUnitsPerDispensingUnit: null);
        var profile = PharmacyUnitConversionService.Build(product, Box, []);

        var result = Conversions().Convert(profile, 1m, Tablet, Milligram);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationProduct.NoUnitConversion", result.FirstError.Code);
    }

    [Fact]
    public void ToStockUnits_WithNoUnitNamed_TreatsTheQuantityAsDispensingUnits()
    {
        var product = Product(unitsPerPackage: 10m, administrationUnitsPerDispensingUnit: null);
        var profile = PharmacyUnitConversionService.Build(product, Box, []);

        Assert.Equal(Tablet, profile.DefaultUnitOfMeasureId);
        Assert.Equal(2m, Conversions().ToStockUnits(profile, 20m, null).Value);
    }

    [Fact]
    public void Product_RefusesHalfAnAdministrationConversion()
    {
        var ex = Assert.Throws<ArgumentException>(() => MedicationProduct.Create(
            Guid.NewGuid(), "P", "Brand", Guid.NewGuid(), 10m,
            packageUnitOfMeasureId: Box, dispensingUnitOfMeasureId: Tablet,
            administrationUnitOfMeasureId: Milligram, administrationUnitsPerDispensingUnit: null));

        Assert.Contains("set together", ex.Message);
    }

    // ---- The dispense reaches the ledger in stock units --------------------------------------

    [Fact]
    public async Task Finalize_TwentyTabletsOfATenTabletBox_IssuesTwoBoxes_AndKeepsTwentyOnTheLine()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == result.Value);
        Assert.Equal(20m, line.Quantity);
        Assert.Equal(world.TabletUomId, line.QuantityUnitOfMeasureId);
        Assert.Equal(2m, line.StockQuantity);

        var transaction = await _fixture.DbContext.InventoryTransactions.AsNoTracking()
            .FirstAsync(t => t.Id == line.InventoryTransactionId);
        Assert.Equal(2m, transaction.Quantity);

        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None);
        Assert.Equal(3m, available);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        Assert.Equal(20m, order.DispensedQuantity);
    }

    [Fact]
    public async Task Finalize_AQuantityEnteredInBoxes_IsStoredInDispensingUnits_AndIssuedAsEntered()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);
        await VerifyAsync(world);

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId,
                [new DispenseLineInput(world.ProductId, 3m, world.LotId, UnitOfMeasureId: world.BoxUomId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var line = await _fixture.DbContext.DispenseLines.AsNoTracking().SingleAsync(l => l.DispenseId == result.Value);
        Assert.Equal(30m, line.Quantity);
        Assert.Equal(3m, line.StockQuantity);

        var available = await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None);
        Assert.Equal(2m, available);
    }

    [Fact]
    public async Task DispensableLots_ShowAvailability_InDispensingUnits_NextToTheStockFigure()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);

        var handler = new GetDispensableLotsQueryHandler(_fixture.DbContext, Gateway(), _clock, Conversions());
        var result = await handler.Handle(new GetDispensableLotsQuery(world.ProductId, world.LocationId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var lot = Assert.Single(result.Value);
        Assert.Equal(5m, lot.AvailableQuantity);
        Assert.Equal(50m, lot.AvailableDispensingUnits);
        Assert.Equal(world.BoxUomId, lot.StockUnitOfMeasureId);
        Assert.Equal(world.TabletUomId, lot.DispensingUnitOfMeasureId);
    }

    // ---- Saving a product: units, groups, facility preference ---------------------------------

    [Fact]
    public async Task Save_AdoptsTheInventoryItemsConversion_SoTheProductCannotDisagreeWithIt()
    {
        var world = await BuildWorldAsync(onHandBoxes: 0m);

        _fixture.DbContext.ItemUnitConversions.Add(ItemUnitConversion.Create(
            world.ItemId, world.BoxUomId, world.TabletUomId, 12m, UnitConversionType.Dispensing, new DateOnly(2026, 1, 1)));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await SaveHandler().Handle(SaveCommand(world) with { UnitsPerPackage = 10m }, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var product = await _fixture.DbContext.MedicationProducts.AsNoTracking().SingleAsync(p => p.Id == world.ProductId);
        Assert.Equal(12m, product.UnitsPerPackage);
    }

    [Fact]
    public async Task Save_RefusesAnUnknownUnit_AndARetiredSubstitutionGroup()
    {
        var world = await BuildWorldAsync(onHandBoxes: 0m);

        var unknownUnit = await SaveHandler().Handle(
            SaveCommand(world) with { AdministrationUnitOfMeasureId = Guid.NewGuid(), AdministrationUnitsPerDispensingUnit = 500m },
            CancellationToken.None);
        Assert.Equal("MedicationProduct.InvalidUnit", unknownUnit.FirstError.Code);

        var group = MedicationSubstitutionGroup.Create("AMOX-500-TAB", "Amoxicillin 500 mg tablets");
        group.Deactivate();
        _fixture.DbContext.MedicationSubstitutionGroups.Add(group);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var retiredGroup = await SaveHandler().Handle(SaveCommand(world) with { SubstitutionGroupId = group.Id }, CancellationToken.None);
        Assert.Equal("MedicationProduct.InvalidSubstitutionGroup", retiredGroup.FirstError.Code);
    }

    [Fact]
    public async Task Save_PreferredFacilities_TakeTheSlotFromTheIncumbent_AndThePreferredQueryFollows()
    {
        var world = await BuildWorldAsync(onHandBoxes: 0m);

        var organization = Organization.Create("ORG", "GreenLand");
        _fixture.DbContext.Organizations.Add(organization);
        await _fixture.DbContext.SaveChangesAsync();
        var north = Facility.Create(organization.Id, "NORTH", "North Hospital", FacilityType.Hospital);
        var south = Facility.Create(organization.Id, "SOUTH", "South Hospital", FacilityType.Hospital);
        _fixture.DbContext.Facilities.AddRange(north, south);

        var otherItem = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-2");
        var generic = MedicationProduct.Create(world.ConceptId, "AMOX-G", "Amoxicillin generic", otherItem.Id, 10m,
            packageUnitOfMeasureId: world.BoxUomId, dispensingUnitOfMeasureId: world.TabletUomId, isPreferred: true);
        _fixture.DbContext.MedicationProducts.Add(generic);
        _fixture.DbContext.MedicationProductFacilityPreferences.Add(
            MedicationProductFacilityPreference.Create(world.ConceptId, north.Id, generic.Id));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // The brand takes North (from the generic) and South (new); the generic stays the enterprise default.
        var saved = await SaveHandler().Handle(
            SaveCommand(world) with { PreferredFacilityIds = [north.Id, south.Id] }, CancellationToken.None);
        Assert.True(saved.IsSuccess, saved.IsFailure ? saved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var rows = await _fixture.DbContext.MedicationProductFacilityPreferences.AsNoTracking()
            .Where(f => f.MedicationConceptId == world.ConceptId).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(world.ProductId, r.MedicationProductId));

        var preferred = new GetPreferredMedicationProductQueryHandler(_fixture.DbContext);
        var atNorth = await preferred.Handle(new GetPreferredMedicationProductQuery(world.ConceptId, north.Id), CancellationToken.None);
        var elsewhere = await preferred.Handle(new GetPreferredMedicationProductQuery(world.ConceptId, Guid.NewGuid()), CancellationToken.None);
        var enterprise = await preferred.Handle(new GetPreferredMedicationProductQuery(world.ConceptId), CancellationToken.None);

        Assert.Equal(world.ProductId, atNorth.Value!.Id);
        Assert.Equal(generic.Id, elsewhere.Value!.Id);
        Assert.Equal(generic.Id, enterprise.Value!.Id);
        Assert.Equal([north.Id, south.Id], atNorth.Value.PreferredFacilityIds.OrderBy(id => id == south.Id).ToList());

        // Dropping South releases it; North stays.
        var narrowed = await SaveHandler().Handle(SaveCommand(world) with { PreferredFacilityIds = [north.Id] }, CancellationToken.None);
        Assert.True(narrowed.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var remaining = await _fixture.DbContext.MedicationProductFacilityPreferences.AsNoTracking()
            .Where(f => f.MedicationConceptId == world.ConceptId).Select(f => f.FacilityId).ToListAsync();
        Assert.Equal([north.Id], remaining);
    }

    [Fact]
    public async Task SubstitutionGroups_AreSavedOnce_ByCode_AndListedWithTheirProductCount()
    {
        var world = await BuildWorldAsync(onHandBoxes: 0m);
        var groups = new SaveMedicationSubstitutionGroupCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var created = await groups.Handle(new SaveMedicationSubstitutionGroupCommand(null, "amox-500-tab", "Amoxicillin 500 mg tablets", "أموكسيسيلين ٥٠٠ ملغ"), CancellationToken.None);
        Assert.True(created.IsSuccess);

        var duplicate = await groups.Handle(new SaveMedicationSubstitutionGroupCommand(null, "AMOX-500-TAB", "Again", null), CancellationToken.None);
        Assert.Equal("MedicationSubstitutionGroup.DuplicateCode", duplicate.FirstError.Code);

        _fixture.DbContext.ChangeTracker.Clear();
        var saved = await SaveHandler().Handle(SaveCommand(world) with { SubstitutionGroupId = created.Value }, CancellationToken.None);
        Assert.True(saved.IsSuccess, saved.IsFailure ? saved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var listed = await new ListMedicationSubstitutionGroupsQueryHandler(_fixture.DbContext)
            .Handle(new ListMedicationSubstitutionGroupsQuery("amox"), CancellationToken.None);
        var group = Assert.Single(listed.Value);
        Assert.Equal("AMOX-500-TAB", group.Code);
        Assert.Equal(1, group.ProductCount);

        var product = await new GetMedicationProductQueryHandler(_fixture.DbContext)
            .Handle(new GetMedicationProductQuery(world.ProductId), CancellationToken.None);
        Assert.Equal("AMOX-500-TAB", product.Value.SubstitutionGroupCode);
        Assert.Equal("Amoxicillin 500 mg tablets", product.Value.SubstitutionGroupNameEn);
    }

    // ---- Helpers -------------------------------------------------------------------------------

    private static MedicationProduct Product(decimal unitsPerPackage, decimal? administrationUnitsPerDispensingUnit) =>
        MedicationProduct.Create(
            Guid.NewGuid(), "AMOX-A", "Amoxil", Guid.NewGuid(), unitsPerPackage,
            packageUnitOfMeasureId: Box, dispensingUnitOfMeasureId: Tablet,
            administrationUnitOfMeasureId: administrationUnitsPerDispensingUnit is null ? null : Milligram,
            administrationUnitsPerDispensingUnit: administrationUnitsPerDispensingUnit);

    private static SaveMedicationProductCommand SaveCommand(World world) =>
        new(
            world.ProductId, world.ConceptId, "AMOX-A", "Amoxil", null, world.ItemId, 10m, null,
            world.BoxUomId, world.TabletUomId, null, null, null, false, null, null, null);

    // ---- A quantity that says what it counts (spec §5.2; HIS-110) -------------------------------
    //
    // "30" against a ten-tablet box is 30 tablets to a prescriber and 30 boxes to a storeman, and
    // before this nothing in the row said which. The readers assumed the product's dispensing unit
    // and were right nearly always.

    [Fact]
    public async Task AnOrderCountedInBoxes_HoldsBoxes_NotTablets()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);

        // Three boxes, said in boxes. Under the old convention this read as three TABLETS and held a
        // third of a box -- the same number meaning a tenth as much stock.
        await SetOrderQuantityAsync(world, quantity: 3m, unitOfMeasureId: world.BoxUomId);
        await VerifyAsync(world);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);

        Assert.NotNull(order.StockReservationId);
        Assert.Equal(3m, order.ReservedStockQuantity);

        Assert.Equal(2m, await Gateway().GetAvailableQuantityAsync(world.ItemId, world.WarehouseId, null, CancellationToken.None));
    }

    [Fact]
    public async Task TheSameOrderCountedInTablets_HoldsATenthOfIt()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);

        await SetOrderQuantityAsync(world, quantity: 30m, unitOfMeasureId: world.TabletUomId);
        await VerifyAsync(world);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);

        // Thirty tablets is three boxes on the shelf -- the conversion, not the convention.
        Assert.Equal(3m, order.ReservedStockQuantity);
    }

    /// <summary>
    /// The compatibility that matters most: an order written before the unit existed keeps its unit
    /// null, and holds exactly what it always held. Nothing was migrated into a different meaning.
    /// </summary>
    [Fact]
    public async Task AnOrderWithNoUnitRecorded_StillHoldsWhatItAlwaysHeld()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);

        await SetOrderQuantityAsync(world, quantity: 30m, unitOfMeasureId: null);
        await VerifyAsync(world);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);

        Assert.Null(order.QuantityUnitOfMeasureId);
        Assert.Equal(3m, order.ReservedStockQuantity);
    }

    [Fact]
    public async Task AQuantityRoundTripsThroughTheStockUnitWithoutDrifting()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);

        var conversions = new PharmacyUnitConversionService(_fixture.DbContext);
        var profile = await conversions.GetProfileAsync(world.ProductId, CancellationToken.None);

        Assert.True(profile.IsSuccess, profile.IsFailure ? profile.FirstError.Message : null);

        var stock = conversions.ToStockUnits(profile.Value, 30m, world.TabletUomId);
        Assert.True(stock.IsSuccess);
        Assert.Equal(3m, stock.Value);

        var back = conversions.ToDispensingUnits(profile.Value, stock.Value, world.BoxUomId);
        Assert.True(back.IsSuccess);
        Assert.Equal(30m, back.Value);
    }

    [Fact]
    public async Task TheUnmappedReport_ListsAQuantityWithNoUnit_AndSaysWhatItIsBeingTreatedAs()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);
        await SetOrderQuantityAsync(world, quantity: 30m, unitOfMeasureId: null);

        var result = await new UnitlessQuantitiesQueryHandler(_fixture.DbContext)
            .Handle(new UnitlessQuantitiesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var row = Assert.Single(result.Value.Where(r => r.Id == world.OrderId));

        Assert.Equal(UnitlessQuantityKind.PharmacyOrder, row.Kind);
        Assert.Equal(30m, row.Quantity);

        // The assumed unit is named, so a reader can see what the row is being treated as while
        // nobody has said -- the difference between a gap and a silent guess.
        Assert.Equal(world.TabletUomId, row.AssumedUnitOfMeasureId);
        Assert.Equal("Tablet", row.AssumedUnitName);
    }

    [Fact]
    public async Task AnOrderWhoseUnitIsRecorded_IsNotOnTheUnmappedReport()
    {
        var world = await BuildWorldAsync(onHandBoxes: 5m);
        await SetOrderQuantityAsync(world, quantity: 3m, unitOfMeasureId: world.BoxUomId);

        var result = await new UnitlessQuantitiesQueryHandler(_fixture.DbContext)
            .Handle(new UnitlessQuantitiesQuery(), CancellationToken.None);

        Assert.DoesNotContain(result.Value, r => r.Id == world.OrderId);
    }

    /// <summary>
    /// The order is written without a quantity, so the test sets one through the entry: the quantity
    /// and its unit are set together at creation, and there is no "change the quantity" command.
    /// </summary>
    private async Task SetOrderQuantityAsync(World world, decimal quantity, Guid? unitOfMeasureId)
    {
        var order = await _fixture.DbContext.PharmacyOrders.SingleAsync(o => o.Id == world.OrderId);
        var entry = _fixture.DbContext.Entry(order);

        entry.Property(nameof(PharmacyOrder.RequestedQuantity)).CurrentValue = quantity;
        entry.Property(nameof(PharmacyOrder.QuantityUnitOfMeasureId)).CurrentValue = unitOfMeasureId;

        // The world's medication is not controlled, so the built-in policy holds nothing for it.
        // These tests are about what the held quantity IS, not about whether policy holds one, so the
        // location is set to hold every verified order.
        var location = await _fixture.DbContext.PharmacyLocations.SingleAsync(l => l.Id == world.LocationId);
        location.SetReservesAllVerifiedOrders(true);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private sealed record World(
        Guid OrderId, Guid ConceptId, Guid ProductId, Guid ItemId, Guid WarehouseId, Guid LocationId, Guid LotId,
        Guid BoxUomId, Guid TabletUomId);

    private async Task VerifyAsync(World world)
    {
        var handler = new VerifyPharmacyOrderCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));
        var result = await handler.Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>An item stocked in boxes, dispensed in tablets, ten to the box; on hand counted in boxes.</summary>
    private async Task<World> BuildWorldAsync(decimal onHandBoxes)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Medication review", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);

        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var box = UnitOfMeasure.Create("BOX", "Box");
        var tablet = UnitOfMeasure.Create("TAB", "Tablet");
        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.AddRange(box, tablet);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = Item.Create("DRUG-BOX", "Amoxicillin 500 mg tablets (box of 10)", category.Id, box.Id, type: ItemType.Drug);
        _fixture.DbContext.Items.Add(item);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(
            concept.Id, "AMOX-A", "Amoxil", item.Id, 10m,
            packageUnitOfMeasureId: box.Id, dispensingUnitOfMeasureId: tablet.Id);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        if (onHandBoxes > 0)
        {
            _fixture.DbContext.StockBalances.Add(StockBalance.Create(
                item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, onHandBoxes));
        }

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg",
            MedicationRoute.Oral, new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
        pharmacyOrder.AssignToLocation(location.Id);
        _fixture.DbContext.PharmacyOrders.Add(pharmacyOrder);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(pharmacyOrder.Id, concept.Id, product.Id, item.Id, warehouse.Id, location.Id, lot.Id, box.Id, tablet.Id);
    }

    public void Dispose() => _fixture.Dispose();
}

/// <summary>HIS-071 (spec §7): the one medication picker matches brands and the therapeutic class too, and ranks a literal code first.</summary>
public class SearchMedicationsQueryTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Search_MatchesBrandName_AndTherapeuticClass_AndRanksTheExactCodeFirst()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var classCatalog = ClinicalCatalog.Create("therapeutic-class", "Therapeutic Classes", null, null, isSystem: true);
        _fixture.DbContext.ClinicalCatalogs.Add(classCatalog);
        await _fixture.DbContext.SaveChangesAsync();
        var penicillins = ClinicalCatalogItem.Create(classCatalog.Id, "PENICILLIN", "Penicillins");
        _fixture.DbContext.ClinicalCatalogItems.Add(penicillins);

        var amox = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId, therapeuticClassItemId: penicillins.Id);
        var coAmox = MedicationConcept.Create("COAMOX", "Co-amoxiclav 625 mg", catalogs.DoseFormId, catalogs.RouteId, therapeuticClassItemId: penicillins.Id);
        var metf = MedicationConcept.Create("METF-500", "Metformin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.AddRange(amox, coAmox, metf);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        _fixture.DbContext.MedicationProducts.Add(MedicationProduct.Create(metf.Id, "GLUC", "Glucophage", item.Id, 1m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new SearchMedicationConceptsQueryHandler(_fixture.DbContext, _clock);

        var byBrand = await handler.Handle(new SearchMedicationConceptsQuery("glucoph"), CancellationToken.None);
        Assert.Equal(["METF-500"], byBrand.Value.Select(c => c.Code).ToList());

        var byClass = await handler.Handle(new SearchMedicationConceptsQuery("penicill"), CancellationToken.None);
        Assert.Equal(["AMOX-500", "COAMOX"], byClass.Value.Select(c => c.Code).OrderBy(c => c).ToList());

        // "amox" is a substring of both names; the one that starts with it comes first.
        var byName = await handler.Handle(new SearchMedicationConceptsQuery("amox"), CancellationToken.None);
        Assert.Equal(["AMOX-500", "COAMOX"], byName.Value.Select(c => c.Code).ToList());

        // A literal code outranks the name match it also is a substring of.
        var byCode = await handler.Handle(new SearchMedicationConceptsQuery("COAMOX"), CancellationToken.None);
        Assert.Equal("COAMOX", byCode.Value[0].Code);
    }

    public void Dispose() => _fixture.Dispose();
}
