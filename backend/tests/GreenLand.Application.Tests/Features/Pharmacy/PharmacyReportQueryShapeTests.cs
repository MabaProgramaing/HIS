using GreenLand.Application.Features.Pharmacy.Analytics;
using GreenLand.Application.Features.Reports;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The two registers §46.4 named and nothing answered (HIS-100): the dispense register and the
/// returns/waste/destruction report.
///
/// Shape tests rather than pipeline tests — what these have to get right is the window, the filter
/// and the arithmetic, and each is a thing somebody reads to answer an inspector.
/// </summary>
public class PharmacyReportQueryShapeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero));

    private static readonly DateOnly June = new(2026, 6, 1);
    private static readonly DateOnly EndOfJune = new(2026, 6, 30);

    [Fact]
    public async Task TheDispenseRegister_ListsWhatLeftInTheWindow_AndNothingOutsideIt()
    {
        var world = await BuildAsync();

        var report = await new DispenseRegisterQueryHandler(_fixture.DbContext)
            .Handle(new DispenseRegisterQuery(June, EndOfJune), CancellationToken.None);

        Assert.True(report.IsSuccess, report.IsFailure ? report.FirstError.Message : null);

        // Two lines in June; the May one is outside the window.
        Assert.Equal(2, report.Value.LineCount);
        Assert.Equal(15m, report.Value.TotalQuantity);
        Assert.Equal(1, report.Value.ControlledLineCount);

        var row = Assert.Single(report.Value.Rows, r => r.IsControlled);
        Assert.Equal(world.PatientName, row.PatientName);
        Assert.Equal("LOT-C", row.LotNumber);
        Assert.Equal(world.LocationName, row.LocationName);
        Assert.Equal(world.PharmacistName, row.DispensedByName);
    }

    [Fact]
    public async Task TheNarcoticRegisterIsTheSameQuestionNarrowed()
    {
        await BuildAsync();

        var narcotic = await new DispenseRegisterQueryHandler(_fixture.DbContext)
            .Handle(new DispenseRegisterQuery(June, EndOfJune, ControlledOnly: true), CancellationToken.None);

        // Narrowed rather than a second report that could disagree with the first.
        Assert.Equal(1, narcotic.Value.LineCount);
        Assert.All(narcotic.Value.Rows, r => Assert.True(r.IsControlled));
    }

    [Fact]
    public async Task TheDispenseRegister_ScopedToAnotherLocation_SeesNothing()
    {
        await BuildAsync();

        var elsewhere = await new DispenseRegisterQueryHandler(_fixture.DbContext)
            .Handle(new DispenseRegisterQuery(June, EndOfJune, PharmacyLocationId: Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(0, elsewhere.Value.LineCount);
        Assert.Empty(elsewhere.Value.Rows);
    }

    [Fact]
    public async Task TheDisposalReport_KeepsRestockedAndWastedApart()
    {
        await BuildAsync();

        var report = await new DisposalReportQueryHandler(_fixture.DbContext)
            .Handle(new DisposalReportQuery(June, EndOfJune), CancellationToken.None);

        Assert.True(report.IsSuccess, report.IsFailure ? report.FirstError.Message : null);

        // Netting these together is how a waste figure disappears.
        Assert.Equal(6m, report.Value.ReturnedToStockQuantity);
        Assert.Equal(2m, report.Value.WastedQuantity);
        Assert.Equal(3m, report.Value.DestroyedQuantity);

        // Two of the eight that came back could not be reused.
        Assert.Equal(25.0m, report.Value.WasteRateOfReturns);

        Assert.Equal(3, report.Value.Rows.Count);
        Assert.Single(report.Value.Rows, r => r.Kind == DisposalKind.ControlledDestruction);
        Assert.Single(report.Value.Rows, r => r.Kind == DisposalKind.ReturnedToStock);
        Assert.Single(report.Value.Rows, r => r.Kind == DisposalKind.ReturnedAndWasted);
    }

    [Fact]
    public async Task TheDisposalReport_WithNothingReturned_ReportsANullRateRatherThanZero()
    {
        await BuildAsync();

        // A month with no returns is not a month with a zero waste rate: the denominator is empty.
        var quiet = await new DisposalReportQueryHandler(_fixture.DbContext)
            .Handle(new DisposalReportQuery(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)), CancellationToken.None);

        Assert.Null(quiet.Value.WasteRateOfReturns);
        Assert.Empty(quiet.Value.Rows);
    }

    [Fact]
    public void EveryPharmacyReportHasARouteAndAPermission()
    {
        var pharmacy = ReportCatalog.All.Where(r => r.Module == "pharmacy").ToList();

        Assert.NotEmpty(pharmacy);

        Assert.All(pharmacy, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Route), $"{r.Key} has no route.");
            Assert.False(string.IsNullOrWhiteSpace(r.PermissionCode), $"{r.Key} has no permission.");
            Assert.StartsWith("/pharmacy/", r.Route, StringComparison.Ordinal);
        });

        // Keys are what saved filters are stored against, so a duplicate would silently merge two
        // people's saved filters into one report.
        Assert.Equal(pharmacy.Select(r => r.Key).Distinct().Count(), pharmacy.Count);
    }

    [Fact]
    public void NoPharmacyReportPromisesAnExportItCannotProduce()
    {
        // CsvExportResultFilter accepts any /pharmacy/ path, so it is tempting to fill these in —
        // but it writes headers from an export column map, and no pharmacy DTO has one. It also only
        // unwraps a list or a paged result, and both registers answer an envelope (totals + rows).
        // An export path here would render a button that hands somebody an English-headed or empty
        // file. ExportColumnMapGuardTests enforces the same rule across every module; this one says
        // plainly that pharmacy's side of it is not built yet.
        var promised = ReportCatalog.All
            .Where(r => r.Module == "pharmacy" && r.ExportPath is not null)
            .Select(r => $"{r.Key} → {r.ExportPath}")
            .ToList();

        Assert.True(
            promised.Count == 0,
            "A pharmacy report offers a CSV export. Before adding one, give its row type an export "
            + "column map and bilingual labels, and make the endpoint answer a list rather than an "
            + "envelope:" + Environment.NewLine + "  " + string.Join(Environment.NewLine + "  ", promised));
    }

    // ---- Fixture -----------------------------------------------------------------------------------

    private sealed record World(string PatientName, string LocationName, string PharmacistName);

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

        var location = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-20), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        var wasteCatalog = ClinicalCatalog.Create("reason-pharmacy-waste", "Waste Reasons", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(wasteCatalog);
        await db.SaveChangesAsync();

        var wasteReason = ClinicalCatalogItem.Create(wasteCatalog.Id, "PREPARED-NOT-USED", "Prepared but not administered");
        db.ClinicalCatalogItems.Add(wasteReason);
        await db.SaveChangesAsync();

        var ordinary = MedicationConcept.Create("PARA-500", "Paracetamol", catalogs.DoseFormId, catalogs.RouteId);
        var controlled = MedicationConcept.Create(
            "MORPH-10", "Morphine", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId);

        db.MedicationConcepts.AddRange(ordinary, controlled);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-1");
        await db.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Paracetamol", "500 mg", MedicationRoute.Oral, "QDS",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Paracetamol 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow.AddDays(-10), ordinary.Id);
        db.PharmacyOrders.Add(pharmacyOrder);

        var ordinaryProduct = MedicationProduct.Create(ordinary.Id, "PARA-P", "Panadol", item.Id, 1m);
        var controlledProduct = MedicationProduct.Create(controlled.Id, "MORPH-P", "Morphine", item.Id, 1m);
        db.MedicationProducts.AddRange(ordinaryProduct, controlledProduct);
        await db.SaveChangesAsync();

        // Two dispenses inside June and one in May, so the window has something to exclude.
        await DispenseAsync(
            "DISP-2026-000001", new DateTimeOffset(2026, 6, 10, 10, 0, 0, TimeSpan.Zero),
            pharmacyOrder.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id, ordinary.Id, ordinaryProduct.Id, item.Id, 10m, "LOT-A");

        var (controlledDispenseId, controlledLineId) = await DispenseAsync(
            "DISP-2026-000002", new DateTimeOffset(2026, 6, 12, 11, 0, 0, TimeSpan.Zero),
            pharmacyOrder.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id, controlled.Id, controlledProduct.Id, item.Id, 5m, "LOT-C");

        await DispenseAsync(
            "DISP-2026-000003", new DateTimeOffset(2026, 5, 20, 11, 0, 0, TimeSpan.Zero),
            pharmacyOrder.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id, ordinary.Id, ordinaryProduct.Id, item.Id, 99m, "LOT-OLD");

        // Six units back on the shelf, two that could not be reused, three destroyed under witness.
        var restocked = PharmacyReturn.Create(
            "RET-2026-000001", controlledDispenseId, pharmacyOrder.Id, patient.Id, encounter.Id, location.Id,
            pharmacist.Id, new DateTimeOffset(2026, 6, 14, 9, 0, 0, TimeSpan.Zero));

        var restockedLine = PharmacyReturnLine.Create(
            restocked.Id, controlledLineId, ordinary.Id, ordinaryProduct.Id, item.Id, 6m, GreenLand.Domain.Entities.Pharmacy.ReturnDisposition.Restock);

        var wasted = PharmacyReturn.Create(
            "RET-2026-000002", controlledDispenseId, pharmacyOrder.Id, patient.Id, encounter.Id, location.Id,
            pharmacist.Id, new DateTimeOffset(2026, 6, 16, 9, 0, 0, TimeSpan.Zero));

        var wastedLine = PharmacyReturnLine.Create(
            wasted.Id, controlledLineId, ordinary.Id, ordinaryProduct.Id, item.Id, 2m,
            GreenLand.Domain.Entities.Pharmacy.ReturnDisposition.Waste, dispositionReasonItemId: wasteReason.Id);

        db.PharmacyReturns.AddRange(restocked, wasted);
        db.PharmacyReturnLines.AddRange(restockedLine, wastedLine);

        var destruction = ControlledDestruction.Collect(
            location.Id, controlled.Id, controlledProduct.Id, 3m,
            new DateTimeOffset(2026, 6, 18, 9, 0, 0, TimeSpan.Zero), pharmacist.Id, Guid.NewGuid());

        destruction.Destroy(
            new DateTimeOffset(2026, 6, 20, 9, 0, 0, TimeSpan.Zero), pharmacist.Id, Guid.NewGuid(), null, "CERT-1");

        db.ControlledDestructions.Add(destruction);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World("Test Patient", "Inpatient Pharmacy", "Pat Pharm");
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
