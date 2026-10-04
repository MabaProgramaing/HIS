using GreenLand.Application.Features.Pharmacy.Labels;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Dispense labels (spec §26, HIS-053): one render-ready label per line with everything the ward
/// needs to read and a GS1 DataMatrix it can scan back to the line.
/// </summary>
public class DispenseLabelTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private GetDispenseLabelsQueryHandler Labels() =>
        new(_fixture.DbContext, new PharmacyLabelTemplateResolver(_fixture.DbContext));

    private ResolveDispenseScanQueryHandler Scan() => new(_fixture.DbContext, _clock);

    [Fact]
    public void Gs1_ComposesEveryAiAndReadsBack_ToTheSameLine()
    {
        var serial = DispenseLabelGs1.Serial("DISP-2026-000123", 2);
        Assert.Equal("DISP-2026-000123/02", serial);
        Assert.True(serial.Length <= 20, "AI 21 allows twenty characters");

        var (elements, payload) = DispenseLabelGs1.Compose("4006381333931", "LOT-A1", new DateOnly(2027, 3, 31), serial);

        Assert.Equal("(01)04006381333931(17)270331(10)LOT-A1(21)DISP-2026-000123/02", elements);
        Assert.Equal("0104006381333931" + "17270331" + "10LOT-A1" + (char)0x1D + "21DISP-2026-000123/02", payload);

        var parsed = Gs1Parser.Parse(payload);
        Assert.Equal("04006381333931", parsed.Gtin);
        Assert.Equal("LOT-A1", parsed.LotNumber);
        Assert.Equal(new DateOnly(2027, 3, 31), parsed.ExpiryDate);
        Assert.Equal(serial, parsed.SerialNumber);
        Assert.Empty(parsed.UnrecognisedSegments);

        Assert.Equal(("DISP-2026-000123", 2), DispenseLabelGs1.ReadSerial(parsed.SerialNumber));
        Assert.Null(DispenseLabelGs1.ReadSerial("SN123456"));
        Assert.Null(DispenseLabelGs1.ReadSerial("DISP-2026-000123/"));
    }

    [Fact]
    public void Gs1_WithoutAValidGtin_CarriesTheSerialAsAnInternalReference()
    {
        // No GTIN, and a GTIN with a wrong check digit, come out the same: (91) only, nothing else
        // attached -- GS1 lets 10, 17 and 21 exist only beside 01.
        foreach (var gtin in new[] { null, "6291234567890" })
        {
            var (elements, payload) = DispenseLabelGs1.Compose(gtin, "LOT-A1", new DateOnly(2027, 3, 31), "DISP-2026-000001/01");

            Assert.Equal("(91)DISP-2026-000001/01", elements);
            Assert.Equal("91DISP-2026-000001/01", payload);

            var parsed = Gs1Parser.Parse(payload);
            Assert.Null(parsed.SerialNumber);
            Assert.Equal("DISP-2026-000001/01", parsed.InternalReference);
            Assert.Equal(("DISP-2026-000001", 1), DispenseLabelGs1.ReadSerial(parsed.InternalReference));
        }
    }

    [Fact]
    public async Task Labels_CarryEveryFieldTheWardNeeds_OnePerLine()
    {
        var world = await BuildWorldAsync();

        var result = await Labels().Handle(new GetDispenseLabelsQuery(world.DispenseId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var sheet = result.Value;

        Assert.Equal(PharmacyLabelTemplateSeeder.DefaultCode, sheet.Template.Code);
        Assert.Equal(62m, sheet.Template.WidthMm);
        Assert.Equal(2, sheet.Templates.Count);
        Assert.Equal(2, sheet.Labels.Count);

        // Which line is first depends on the ids; the ordinal and the serial must agree with the sheet.
        var label = sheet.Labels.Single(l => l.DispenseLineId == world.AmoxLineId);
        Assert.Equal(sheet.Labels.ToList().IndexOf(label) + 1, label.LineOrdinal);
        Assert.Equal("DISP-2026-000123", label.DispenseNumber);
        Assert.Equal($"DISP-2026-000123/{label.LineOrdinal:00}", label.LabelSerial);
        Assert.Equal("Test Patient", label.PatientName);
        Assert.Equal(world.Mrn, label.PatientMrn);
        Assert.Equal("Amoxicillin", label.MedicationGenericName);
        Assert.Equal("أموكسيسيلين", label.MedicationGenericNameAr);
        Assert.Equal("500 mg", label.StrengthDisplay);
        Assert.Equal("Tablet", label.DoseFormName);
        Assert.Equal("Amoxil", label.BrandName);
        Assert.Equal("500 mg", label.DoseInstruction);
        Assert.Equal("TDS", label.FrequencyInstruction);
        Assert.Equal("Oral", label.RouteDisplay);
        Assert.Equal("After food", label.Instructions);
        Assert.Equal(21m, label.Quantity);
        Assert.Equal("LOT-A1", label.LotNumber);
        Assert.Equal(new DateOnly(2027, 3, 31), label.ExpiryDate);
        Assert.Null(label.BeyondUseDate);
        Assert.True(label.IsHighAlert);
        Assert.True(label.IsLookAlikeSoundAlike);
        Assert.True(label.IsControlled);
        Assert.True(label.RequiresRefrigeration);
        Assert.False(label.IsSubstitution);
        Assert.Equal("Outpatient Pharmacy", label.PharmacyLocationName);
        Assert.Equal("04006381333931", label.Gtin);
        Assert.Equal($"(01)04006381333931(17)270331(10)LOT-A1(21){label.LabelSerial}", label.Gs1ElementString);
        Assert.Contains((char)0x1D, label.Gs1Payload);

        // The second line has no lot and no product GTIN: the item's GTIN stands in, and no AI 10 / 17.
        var second = sheet.Labels.Single(l => l.DispenseLineId == world.PlainLineId);
        Assert.NotEqual(label.LineOrdinal, second.LineOrdinal);
        Assert.Equal($"(01)00000012345670(21){second.LabelSerial}", second.Gs1ElementString);
        Assert.False(second.IsHighAlert);
    }

    [Fact]
    public async Task Labels_CanBeNarrowedToChosenLines_AndAnotherTemplate()
    {
        var world = await BuildWorldAsync();

        var large = _fixture.DbContext.LabelTemplates.Single(t => t.Code == PharmacyLabelTemplateSeeder.LargeCode);

        var result = await Labels().Handle(
            new GetDispenseLabelsQuery(world.DispenseId, [world.PlainLineId], large.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(100m, result.Value.Template.WidthMm);
        var label = Assert.Single(result.Value.Labels);
        // The ordinal is the line's place in the dispense, not in the selection.
        var all = (await Labels().Handle(new GetDispenseLabelsQuery(world.DispenseId), CancellationToken.None)).Value.Labels;
        Assert.Equal(all.Single(l => l.DispenseLineId == world.PlainLineId).LineOrdinal, label.LineOrdinal);
    }

    [Fact]
    public async Task Scan_ResolvesThePayloadTheElementStringAndTheBareSerial_ToTheLine()
    {
        var world = await BuildWorldAsync();
        var sheet = (await Labels().Handle(new GetDispenseLabelsQuery(world.DispenseId), CancellationToken.None)).Value;
        var label = sheet.Labels.Single(l => l.DispenseLineId == world.AmoxLineId);

        foreach (var code in new[] { label.Gs1Payload, label.Gs1ElementString, label.LabelSerial, "]d2" + label.Gs1Payload })
        {
            var result = await Scan().Handle(new ResolveDispenseScanQuery(code), CancellationToken.None);

            Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
            Assert.Equal(label.DispenseLineId, result.Value.DispenseLineId);
            Assert.Equal(world.DispenseId, result.Value.DispenseId);
            Assert.Equal(world.Mrn, result.Value.PatientMrn);
            Assert.Equal("Amoxicillin", result.Value.MedicationGenericName);
            Assert.Empty(result.Value.Warnings);
        }
    }

    [Fact]
    public async Task Scan_WarnsWhenTheLabelAndTheRecordDisagree_AndRefusesWhatIsNotALabel()
    {
        var world = await BuildWorldAsync();
        var amox = (await Labels().Handle(new GetDispenseLabelsQuery(world.DispenseId), CancellationToken.None)).Value.Labels
            .Single(l => l.DispenseLineId == world.AmoxLineId);

        var tampered = await Scan().Handle(
            new ResolveDispenseScanQuery($"(01)04006381333931(17)270430(10)LOT-B9(21){amox.LabelSerial}"), CancellationToken.None);

        Assert.True(tampered.IsSuccess);
        Assert.Equal(2, tampered.Value.Warnings.Count);

        var unknownLine = await Scan().Handle(new ResolveDispenseScanQuery("DISP-2026-000123/09"), CancellationToken.None);
        Assert.Equal("DispenseLine.NotFound", unknownLine.FirstError.Code);

        var carton = await Scan().Handle(new ResolveDispenseScanQuery("0104006381333931" + "10LOT-A1"), CancellationToken.None);
        Assert.Equal("DispenseScan.NotADispenseLabel", carton.FirstError.Code);
    }

    [Fact]
    public async Task Seeder_AddsTwoDispenseTemplatesOnce_AndLeavesAHospitalsOwnAlone()
    {
        await PharmacyLabelTemplateSeeder.SeedAsync(_fixture.DbContext);
        await PharmacyLabelTemplateSeeder.SeedAsync(_fixture.DbContext);

        var templates = _fixture.DbContext.LabelTemplates.Where(t => t.Purpose == LabelPurpose.PatientLabel).ToList();
        Assert.Equal(2, templates.Count);
        Assert.Single(templates, t => t.IsDefault);

        _fixture.DbContext.LabelTemplates.RemoveRange(templates);
        _fixture.DbContext.LabelTemplates.Add(LabelTemplate.Create("OWN", "Ours", LabelPurpose.PatientLabel, LabelSymbology.QrCode, 50m, 25m));
        await _fixture.DbContext.SaveChangesAsync();

        await PharmacyLabelTemplateSeeder.SeedAsync(_fixture.DbContext);

        Assert.Single(_fixture.DbContext.LabelTemplates.Where(t => t.Purpose == LabelPurpose.PatientLabel));
    }

    private sealed record World(Guid DispenseId, Guid AmoxLineId, Guid PlainLineId, string Mrn);

    private async Task<World> BuildWorldAsync()
    {
        var db = _fixture.DbContext;
        await PharmacyLabelTemplateSeeder.SeedAsync(db);

        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var prescriber = AppUser.Create("prescriber", "hash", PersonName.Create("Dr", "Presc"), ContactInfo.Create("prescriber@example.test"));
        db.AppUsers.AddRange(pharmacist, prescriber);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Outpatient, "Medication review", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create(
            "AMOX-500", "Amoxicillin", catalogs.DoseFormId, catalogs.RouteId,
            genericNameAr: "أموكسيسيلين", strengthDisplay: "500 mg",
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId,
            isHighAlert: true, lasaGroupItemId: catalogs.IngredientId, requiresRefrigeration: true);
        var plainConcept = MedicationConcept.Create("PARA-500", "Paracetamol", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.AddRange(concept, plainConcept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        var plainItem = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-2");
        // The seeder detached it; re-attach so the GTIN is saved.
        db.Items.Attach(plainItem);
        plainItem.SetGlobalIdentifiers("12345670");
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 21m, globalTradeItemNumber: "4006381333931");
        var plainProduct = MedicationProduct.Create(plainConcept.Id, "PARA-A", "Panadol", plainItem.Id, 20m);
        db.MedicationProducts.AddRange(product, plainProduct);

        var lot = StockLot.Create(item.Id, "LOT-A1", new DateOnly(2027, 3, 31));
        db.StockLots.Add(lot);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS", new DateOnly(2026, 6, 1), prescriber.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral, new DateOnly(2026, 6, 1), _clock.UtcNow,
            concept.Id, doseDisplay: "500 mg", frequencyDisplay: "TDS", instructions: "After food");
        pharmacyOrder.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(pharmacyOrder);
        await db.SaveChangesAsync();

        var dispense = Dispense.Create("DISP-2026-000123", pharmacyOrder.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id);
        db.Dispenses.Add(dispense);
        await db.SaveChangesAsync();

        var first = DispenseLine.Create(dispense.Id, concept.Id, product.Id, item.Id, 21m, lot.Id, "LOT-A1", new DateOnly(2027, 3, 31));

        // The lot-tracked line states its single lot as one share (HIS-144). The second line names no
        // lot at all -- an item that is not lot-tracked -- and is left exactly as it was, which is
        // also what proves the guard does not fire on that path.
        first.AllocateLots([new LotShare(lot.Id, 21m, 1, "LOT-A1", new DateOnly(2027, 3, 31))]);

        var second = DispenseLine.Create(dispense.Id, plainConcept.Id, plainProduct.Id, plainItem.Id, 10m);
        db.DispenseLines.AddRange(first, second);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(dispense.Id, first.Id, second.Id, patient.Mrn);
    }

    public void Dispose() => _fixture.Dispose();
}
