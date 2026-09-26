using GreenLand.Application.Features.Pharmacy.Analytics;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The rest of §46.3 (HIS-121): consumption cut by product, location and department, fast and slow
/// movers, stock-out exposure, recall exposure, and the drill from a figure to its rows.
///
/// <para>
/// Shape tests rather than pipeline tests, as the task asks. What each figure has to get right is
/// the window, the grouping and the arithmetic — and, above all, that the figures <b>agree with
/// each other</b>. The first test here holds the new per-medication grouping against HIS-100's
/// existing report, so the two cannot drift apart silently.
/// </para>
/// </summary>
public class ConsumptionAnalyticsShapeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 25, 9, 0, 0, TimeSpan.Zero));

    private static readonly DateOnly June = new(2026, 6, 1);
    private static readonly DateOnly EndOfJune = new(2026, 6, 30);

    private GetConsumptionByDimensionQueryHandler ByDimension() => new(_fixture.DbContext, _clock);

    private GetMedicationMoversQueryHandler Movers() => new(_fixture.DbContext, _clock);

    private GetConsumptionDrillQueryHandler Drill() => new(_fixture.DbContext, _clock);

    // ---- The figures must agree with each other -------------------------------------------------

    [Fact]
    public async Task GroupedByMedication_IsTheSameArithmeticAsTheReportHis100AlreadyServes()
    {
        await BuildAsync();

        var existing = await new GetConsumptionReportQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetConsumptionReportQuery(June, EndOfJune), CancellationToken.None);

        var grouped = await ByDimension().Handle(
            new GetConsumptionByDimensionQuery(ConsumptionDimension.Medication, June, EndOfJune),
            CancellationToken.None);

        Assert.True(existing.IsSuccess, existing.IsFailure ? existing.FirstError.Message : null);
        Assert.True(grouped.IsSuccess, grouped.IsFailure ? grouped.FirstError.Message : null);

        // The whole reason the new figures go through one reader: a second, independently written
        // sum is how a total stops matching the report next to it.
        Assert.Equal(existing.Value.TotalDispensed, grouped.Value.TotalDispensed);
        Assert.Equal(existing.Value.TotalReturned, grouped.Value.TotalReturned);
        Assert.Equal(existing.Value.TotalWasted, grouped.Value.TotalWasted);
        Assert.Equal(existing.Value.Rows.Count, grouped.Value.Rows.Count);

        foreach (var row in existing.Value.Rows)
        {
            var mine = Assert.Single(grouped.Value.Rows, r => r.GroupId == row.MedicationConceptId);
            Assert.Equal(row.QuantityDispensed, mine.QuantityDispensed);
            Assert.Equal(row.QuantityReturned, mine.QuantityReturned);
            Assert.Equal(row.QuantityWasted, mine.QuantityWasted);
            Assert.Equal(row.NetQuantity, mine.NetQuantity);
            Assert.Equal(row.PatientCount, mine.PatientCount);
        }
    }

    // ---- The new cuts ------------------------------------------------------------------------------

    [Fact]
    public async Task GroupedByProduct_SplitsWhatTheMedicationCutCombines()
    {
        var world = await BuildAsync();

        var byProduct = await ByDimension().Handle(
            new GetConsumptionByDimensionQuery(ConsumptionDimension.Product, June, EndOfJune),
            CancellationToken.None);

        Assert.True(byProduct.IsSuccess, byProduct.IsFailure ? byProduct.FirstError.Message : null);

        // Two brands of the same medication: one row each here, one row combined under Medication.
        var panadol = Assert.Single(byProduct.Value.Rows, r => r.GroupId == world.PanadolProductId);
        var generic = Assert.Single(byProduct.Value.Rows, r => r.GroupId == world.GenericParacetamolProductId);

        Assert.Equal(10m, panadol.QuantityDispensed);
        Assert.Equal(4m, generic.QuantityDispensed);
        Assert.Equal("Panadol", panadol.GroupName);

        var byMedication = await ByDimension().Handle(
            new GetConsumptionByDimensionQuery(ConsumptionDimension.Medication, June, EndOfJune),
            CancellationToken.None);

        var combined = Assert.Single(byMedication.Value.Rows, r => r.GroupId == world.ParacetamolConceptId);
        Assert.Equal(14m, combined.QuantityDispensed);

        // And the two cuts total the same, which is the property that makes either trustworthy.
        Assert.Equal(byMedication.Value.TotalDispensed, byProduct.Value.TotalDispensed);
    }

    [Fact]
    public async Task GroupedByLocation_AndByDepartment_ReadTheStructuredIdsRatherThanTheTypedNames()
    {
        var world = await BuildAsync();

        var byLocation = await ByDimension().Handle(
            new GetConsumptionByDimensionQuery(ConsumptionDimension.PharmacyLocation, June, EndOfJune),
            CancellationToken.None);

        Assert.Equal(2, byLocation.Value.Rows.Count);
        var inpatient = Assert.Single(byLocation.Value.Rows, r => r.GroupId == world.InpatientLocationId);
        Assert.Equal("Inpatient Pharmacy", inpatient.GroupName);
        Assert.Equal("IPD", inpatient.GroupCode);

        var byDepartment = await ByDimension().Handle(
            new GetConsumptionByDimensionQuery(ConsumptionDimension.Department, June, EndOfJune),
            CancellationToken.None);

        // The department is the encounter's DepartmentItemId — a reference id, never the legacy
        // free-text field beside it, because a report grouped on typed names cannot be totalled.
        var cardiology = Assert.Single(byDepartment.Value.Rows, r => r.GroupId == world.CardiologyItemId);
        Assert.Equal("Cardiology", cardiology.GroupName);
        Assert.Equal(14m, cardiology.QuantityDispensed);
    }

    [Fact]
    public async Task ADispenseWhoseEncounterNamesNoDepartment_GetsItsOwnRow_RatherThanVanishing()
    {
        var world = await BuildAsync();

        var byDepartment = await ByDimension().Handle(
            new GetConsumptionByDimensionQuery(ConsumptionDimension.Department, June, EndOfJune),
            CancellationToken.None);

        // A report whose rows do not add up to its own total is worse than one with an awkward row.
        var unattributed = Assert.Single(byDepartment.Value.Rows, r => r.GroupId == null);
        Assert.Equal("Unattributed", unattributed.GroupName);
        Assert.Equal(5m, unattributed.QuantityDispensed);

        Assert.Equal(
            byDepartment.Value.TotalDispensed,
            byDepartment.Value.Rows.Sum(r => r.QuantityDispensed));

        Assert.NotEqual(Guid.Empty, world.CardiologyItemId);
    }

    [Fact]
    public async Task TheWindowExcludesWhatFallsOutsideIt_OnEveryCut()
    {
        await BuildAsync();

        // May's 99 units are outside June and must not appear on any grouping.
        foreach (var dimension in Enum.GetValues<ConsumptionDimension>())
        {
            var report = await ByDimension().Handle(
                new GetConsumptionByDimensionQuery(dimension, June, EndOfJune), CancellationToken.None);

            Assert.True(report.IsSuccess, report.IsFailure ? report.FirstError.Message : null);
            Assert.Equal(19m, report.Value.TotalDispensed);
        }
    }

    [Fact]
    public async Task APeriodThatEndsBeforeItStarts_IsRefused_RatherThanReturningNothingQuietly()
    {
        await BuildAsync();

        var backwards = await ByDimension().Handle(
            new GetConsumptionByDimensionQuery(ConsumptionDimension.Medication, EndOfJune, June),
            CancellationToken.None);

        // An empty report and an impossible question look identical to a reader; only one of them
        // means "there was nothing".
        Assert.True(backwards.IsFailure);
        Assert.Equal("Consumption.BadPeriod", backwards.FirstError.Code);
    }

    // ---- Movers ---------------------------------------------------------------------------------------

    [Fact]
    public async Task MoversRankOnce_AndOnlyRankWhatActuallyMoved()
    {
        var world = await BuildAsync();

        var movers = await Movers().Handle(new GetMedicationMoversQuery(June, EndOfJune), CancellationToken.None);

        Assert.True(movers.IsSuccess, movers.IsFailure ? movers.FirstError.Message : null);

        // Two medications moved in June. The third concept was never dispensed at all, and a
        // medicine nobody dispensed is an absence rather than a slow mover.
        Assert.Equal(2, movers.Value.RankedCount);
        Assert.DoesNotContain(movers.Value.Fastest, r => r.MedicationConceptId == world.NeverDispensedConceptId);
        Assert.DoesNotContain(movers.Value.Slowest, r => r.MedicationConceptId == world.NeverDispensedConceptId);

        var fastest = movers.Value.Fastest[0];
        Assert.Equal(1, fastest.Rank);
        Assert.Equal(world.ParacetamolConceptId, fastest.MedicationConceptId);

        // The slow end keeps its rank in the full ordering, so a reader sees "2 of 2" rather than
        // "1st slowest", which reads like the opposite of what it is.
        var slowest = movers.Value.Slowest[0];
        Assert.Equal(movers.Value.RankedCount, slowest.Rank);
        Assert.Equal(world.MorphineConceptId, slowest.MedicationConceptId);

        // Two ranked rows, and with only two they are the whole period: the shares must account
        // for all of it, or the percentages are decoration rather than a measure.
        Assert.Equal(100m, fastest.ShareOfTotal + slowest.ShareOfTotal);
        Assert.Equal(movers.Value.TotalNetQuantity, fastest.NetQuantity + slowest.NetQuantity);
    }

    // ---- The drill-through ------------------------------------------------------------------------------

    [Fact]
    public async Task TheDrillReturnsExactlyTheRowsBehindTheFigure_AndTotalsToIt()
    {
        var world = await BuildAsync();

        var byProduct = await ByDimension().Handle(
            new GetConsumptionByDimensionQuery(ConsumptionDimension.Product, June, EndOfJune),
            CancellationToken.None);

        var panadol = Assert.Single(byProduct.Value.Rows, r => r.GroupId == world.PanadolProductId);

        var drill = await Drill().Handle(
            new GetConsumptionDrillQuery(ConsumptionDimension.Product, world.PanadolProductId, June, EndOfJune),
            CancellationToken.None);

        Assert.True(drill.IsSuccess, drill.IsFailure ? drill.FirstError.Message : null);

        // The figure and its detail come from the same reader and the same key function, so this
        // equality is structural rather than a coincidence somebody has to maintain.
        Assert.Equal(panadol.QuantityDispensed, drill.Value.TotalQuantity);

        var row = Assert.Single(drill.Value.Rows);
        Assert.Equal("Panadol", row.ProductName);
        Assert.Equal("Test Patient", row.PatientName);
        Assert.Equal("Inpatient Pharmacy", row.LocationName);
        Assert.Equal("Cardiology", row.DepartmentName);
        Assert.Equal("LOT-A", row.LotNumber);
    }

    [Fact]
    public async Task DrillingIntoACellWithNothingBehindIt_IsAnEmptyAnswer_NotAnError()
    {
        await BuildAsync();

        var drill = await Drill().Handle(
            new GetConsumptionDrillQuery(ConsumptionDimension.Product, Guid.NewGuid(), June, EndOfJune),
            CancellationToken.None);

        Assert.True(drill.IsSuccess);
        Assert.Equal(0, drill.Value.LineCount);
        Assert.Empty(drill.Value.Rows);
    }

    // ---- Stock-outs and recalls --------------------------------------------------------------------------

    [Fact]
    public async Task StockOutExposure_ReportsWhatIsOutNow_AndForHowLong()
    {
        var world = await BuildAsync();

        var exposure = await new GetStockOutExposureQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetStockOutExposureQuery(), CancellationToken.None);

        Assert.True(exposure.IsSuccess, exposure.IsFailure ? exposure.FirstError.Message : null);

        // Deliberately not a frequency: PharmacyStockWorklistItem reuses one row per condition and
        // Evaluate overwrites DetectedAt when it reopens, so how many times an item has stocked out
        // is simply not recorded anywhere. This reports what the data can honestly answer.
        Assert.Equal(1, exposure.Value.OpenStockOutCount);

        var row = Assert.Single(exposure.Value.Rows);
        Assert.Equal(world.MorphineConceptId, row.MedicationConceptId);
        Assert.Equal(6, row.OpenDays);
        Assert.Equal(3, row.OpenDemandCount);

        // A resolved line is not something the pharmacy is living with.
        Assert.DoesNotContain(exposure.Value.Rows, r => r.MedicationConceptId == world.ParacetamolConceptId);
    }

    [Fact]
    public async Task RecallExposure_SplitsByHowTheLotLeft_AndKeepsOutstandingApartFromRetrieved()
    {
        await BuildAsync();

        var exposure = await new GetRecallExposureQueryHandler(_fixture.DbContext, _clock)
            .Handle(new GetRecallExposureQuery(June, EndOfJune), CancellationToken.None);

        Assert.True(exposure.IsSuccess, exposure.IsFailure ? exposure.FirstError.Message : null);
        Assert.Equal(1, exposure.Value.RecallCount);
        Assert.Equal(2, exposure.Value.Rows.Count);

        // "Where did it go" has four different answers with four different chases behind them.
        var dispensed = Assert.Single(exposure.Value.Rows, r => r.ExposureKind == RecallExposureKind.Dispense);
        Assert.Equal(10m, dispensed.Quantity);
        Assert.Equal(4m, dispensed.RetrievedQuantity);
        Assert.Equal(6m, dispensed.OutstandingQuantity);
        Assert.Equal(1, dispensed.PatientCount);

        var kit = Assert.Single(exposure.Value.Rows, r => r.ExposureKind == RecallExposureKind.Kit);
        Assert.Equal(0m, kit.RetrievedQuantity);

        // Outstanding leads, because that is the part somebody still has to chase.
        Assert.Equal(RecallExposureKind.Dispense, exposure.Value.Rows[0].ExposureKind);
    }

    // ---- Fixture ------------------------------------------------------------------------------------------

    private sealed record World(
        Guid ParacetamolConceptId,
        Guid MorphineConceptId,
        Guid NeverDispensedConceptId,
        Guid PanadolProductId,
        Guid GenericParacetamolProductId,
        Guid InpatientLocationId,
        Guid OutpatientLocationId,
        Guid CardiologyItemId);

    private async Task<World> BuildAsync()
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var inpatient = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        var outpatient = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        db.PharmacyLocations.AddRange(inpatient, outpatient);

        // "department" is not part of the shared pharmacy seed, so creating it here cannot collide
        // with it — ClinicalCatalogs.Code is unique and a second one fails the whole class.
        var departments = ClinicalCatalog.Create("department", "Clinical Departments", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(departments);
        await db.SaveChangesAsync();

        var cardiology = ClinicalCatalogItem.Create(departments.Id, "CARDIO", "Cardiology");
        db.ClinicalCatalogItems.Add(cardiology);
        await db.SaveChangesAsync();

        // One encounter names its department; one deliberately does not, so "Unattributed" has
        // something real behind it.
        var attributed = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-20),
            providerId: pharmacist.Id, departmentItemId: cardiology.Id);

        var unattributed = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Clinic", "Main", _clock.UtcNow.AddDays(-20), providerId: pharmacist.Id);

        db.Encounters.AddRange(attributed, unattributed);
        await db.SaveChangesAsync();

        var paracetamol = MedicationConcept.Create("PARA-500", "Paracetamol", catalogs.DoseFormId, catalogs.RouteId);
        var morphine = MedicationConcept.Create(
            "MORPH-10", "Morphine", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId);
        var never = MedicationConcept.Create("NEVER-1", "Never dispensed", catalogs.DoseFormId, catalogs.RouteId);

        db.MedicationConcepts.AddRange(paracetamol, morphine, never);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-1");
        await db.SaveChangesAsync();

        var order = MedicationOrder.Create(
            patient.Id, attributed.Id, "Paracetamol", "500 mg", MedicationRoute.Oral, "QDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(order);
        await db.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            order.Id, patient.Id, attributed.Id, "Paracetamol 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow.AddDays(-20), paracetamol.Id);
        db.PharmacyOrders.Add(pharmacyOrder);

        // Two brands of the same medication, so the product cut splits what the medication cut adds.
        var panadol = MedicationProduct.Create(paracetamol.Id, "PARA-P", "Panadol", item.Id, 1m);
        var genericParacetamol = MedicationProduct.Create(paracetamol.Id, "PARA-G", "Paracetamol (generic)", item.Id, 1m);
        var morphineProduct = MedicationProduct.Create(morphine.Id, "MORPH-P", "Morphine", item.Id, 1m);
        db.MedicationProducts.AddRange(panadol, genericParacetamol, morphineProduct);
        await db.SaveChangesAsync();

        var (_, panadolLineId) = await DispenseAsync(
            "DISP-2026-000001", new DateTimeOffset(2026, 6, 10, 10, 0, 0, TimeSpan.Zero),
            pharmacyOrder.Id, patient.Id, attributed.Id, inpatient.Id, pharmacist.Id,
            paracetamol.Id, panadol.Id, item.Id, 10m, "LOT-A");

        await DispenseAsync(
            "DISP-2026-000002", new DateTimeOffset(2026, 6, 12, 10, 0, 0, TimeSpan.Zero),
            pharmacyOrder.Id, patient.Id, attributed.Id, inpatient.Id, pharmacist.Id,
            paracetamol.Id, genericParacetamol.Id, item.Id, 4m, "LOT-B");

        // The outpatient one hangs off the encounter with no department.
        await DispenseAsync(
            "DISP-2026-000003", new DateTimeOffset(2026, 6, 14, 10, 0, 0, TimeSpan.Zero),
            pharmacyOrder.Id, patient.Id, unattributed.Id, outpatient.Id, pharmacist.Id,
            morphine.Id, morphineProduct.Id, item.Id, 5m, "LOT-C");

        // May: outside the window on every cut.
        await DispenseAsync(
            "DISP-2026-000004", new DateTimeOffset(2026, 5, 20, 10, 0, 0, TimeSpan.Zero),
            pharmacyOrder.Id, patient.Id, attributed.Id, inpatient.Id, pharmacist.Id,
            paracetamol.Id, panadol.Id, item.Id, 99m, "LOT-OLD");

        // One stock-out open for six days, and one already resolved.
        var openStockOut = PharmacyStockWorklistItem.Open(
            inpatient.Id, warehouse.Id, item.Id, morphineProduct.Id, morphine.Id,
            PharmacyStockWorklistKind.StockOut, _clock.UtcNow.AddDays(-6));

        // Evaluate is what carries the demand figures, and re-evaluating at the same instant must
        // not move DetectedAt -- the row is only six days old.
        openStockOut.Evaluate(0m, null, 3, 12m, _clock.UtcNow.AddDays(-6));

        // Its own Inventory item: the worklist is unique on (location, INVENTORY ITEM, kind, lot),
        // not on the product, so two rows sharing an item collide however different the medicine is.
        var otherItem = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-2");

        var resolvedStockOut = PharmacyStockWorklistItem.Open(
            inpatient.Id, warehouse.Id, otherItem.Id, panadol.Id, paracetamol.Id,
            PharmacyStockWorklistKind.StockOut, _clock.UtcNow.AddDays(-20));
        resolvedStockOut.Resolve(_clock.UtcNow.AddDays(-18));

        db.PharmacyStockWorklistItems.AddRange(openStockOut, resolvedStockOut);

        // One recall that reached a patient and a ward kit. Every id here is a real row: the
        // follow-up has hard foreign keys to the recall, the lot and the kit, which is the point --
        // a traceability record pointing at nothing would trace nothing.
        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2027, 1, 31));
        db.StockLots.Add(lot);

        var recall = ProductRecall.Create(
            _ => "RECALL-2026-0001", item.Id, RecallSource.Manufacturer, RecallClassification.ClassII,
            "Particulate contamination", new DateTimeOffset(2026, 6, 15, 8, 0, 0, TimeSpan.Zero));

        db.ProductRecalls.Add(recall);

        var template = MedicationKitTemplate.Create("CART-1", "Emergency cart", inpatient.Id);
        db.MedicationKitTemplates.Add(template);
        await db.SaveChangesAsync();

        var kit = MedicationKit.Create(template.Id, "CART-1-001", inpatient.Id);
        db.MedicationKits.Add(kit);
        await db.SaveChangesAsync();

        var recallId = recall.Id;
        var lotId = lot.Id;

        var toPatient = RecallFollowUp.ForDispenseLine(recallId, lotId, panadolLineId, 10m, patient.Id);

        // A returned item has to reference the document that proves it came back (spec §39) --
        // the entity refuses the record without one, and that rule is respected rather than routed
        // around, because "four units came back" with no evidence is exactly what it exists to stop.
        toPatient.Record(
            RecallFollowUpStatus.Returned, pharmacist.Id, new DateTimeOffset(2026, 6, 17, 9, 0, 0, TimeSpan.Zero),
            patientContactReference: "CALL-2026-0001", evidenceReference: "RET-NOTE-0001", notes: null,
            retrievedQuantity: 4m);

        var toKit = RecallFollowUp.ForKit(recallId, lotId, kit.Id, 6m, null, null);

        db.RecallFollowUps.AddRange(toPatient, toKit);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            paracetamol.Id, morphine.Id, never.Id, panadol.Id, genericParacetamol.Id,
            inpatient.Id, outpatient.Id, cardiology.Id);
    }

    private async Task<(Guid DispenseId, Guid LineId)> DispenseAsync(
        string number,
        DateTimeOffset finalizedAt,
        Guid pharmacyOrderId,
        Guid patientId,
        Guid encounterId,
        Guid locationId,
        Guid pharmacistId,
        Guid conceptId,
        Guid productId,
        Guid itemId,
        decimal quantity,
        string lotNumber)
    {
        var db = _fixture.DbContext;

        var dispense = Dispense.Create(number, pharmacyOrderId, patientId, encounterId, locationId, pharmacistId);

        var line = DispenseLine.Create(
            dispense.Id, conceptId, productId, itemId, quantity, null, lotNumber, new DateOnly(2027, 1, 31));

        dispense.BeginStockCommit(finalizedAt);
        dispense.CompleteStockCommit(finalizedAt, isComplete: true);

        db.Dispenses.Add(dispense);
        db.DispenseLines.Add(line);
        await db.SaveChangesAsync();

        return (dispense.Id, line.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
