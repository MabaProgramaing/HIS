using GreenLand.Application.Features.Pharmacy.Labels;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-081 (spec §26): a label class decides what the label must carry, and a template cannot drop
/// those blocks. Printing is recorded; reprinting a controlled or high-alert label without a coded
/// reason is refused. A scanned code that is not the line stops the scanner hard for controlled,
/// hazardous and high-alert products, and warns for everything else.
/// </summary>
public class PharmacyLabelTemplateTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private SavePharmacyLabelTemplateCommandHandler SaveTemplate() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private PharmacyLabelTemplatesQueryHandler Templates() => new(_fixture.DbContext);

    private RecordLabelPrintCommandHandler Print() =>
        new(
            _fixture.DbContext,
            new PharmacyLabelTemplateResolver(_fixture.DbContext),
            _fixture.UnitOfWork,
            _currentUser,
            _clock);

    private CheckLabelScanQueryHandler CheckScan() => new(_fixture.DbContext);

    private LabelPrintHistoryQueryHandler History() => new(_fixture.DbContext);

    [Fact]
    public void EachClass_DeclaresWhatItsLabelMustCarry()
    {
        // The point of a class: a compounded label without a beyond-use date is not a preference.
        Assert.Contains(LabelBlock.BeyondUseDate, PharmacyLabelTemplate.MandatoryBlocks(PharmacyLabelClass.Compounded));
        Assert.Contains(LabelBlock.HazardWarning, PharmacyLabelTemplate.MandatoryBlocks(PharmacyLabelClass.Hazardous));
        Assert.Contains(LabelBlock.Directions, PharmacyLabelTemplate.MandatoryBlocks(PharmacyLabelClass.OutpatientPrescription));
        Assert.Contains(LabelBlock.LotAndExpiry, PharmacyLabelTemplate.MandatoryBlocks(PharmacyLabelClass.Controlled));

        // Every class identifies the patient and carries a scannable code -- except a repackaged
        // bulk label, which is not patient-specific.
        foreach (var labelClass in Enum.GetValues<PharmacyLabelClass>())
            Assert.Contains(LabelBlock.Barcode, PharmacyLabelTemplate.MandatoryBlocks(labelClass));

        Assert.DoesNotContain(LabelBlock.PatientIdentifiers, PharmacyLabelTemplate.MandatoryBlocks(PharmacyLabelClass.Repackaged));
    }

    [Fact]
    public async Task ATemplateThatDropsAMandatoryBlock_IsRefused()
    {
        var result = await SaveTemplate().Handle(
            new SavePharmacyLabelTemplateCommand(
                null, "HAZ-1", "Cytotoxic label", null, PharmacyLabelClass.Hazardous, null, 70m, 40m,
                LabelLanguageOrder.EnglishFirst,
                // No hazard warning: the one block that makes it a hazardous label.
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.StorageLine]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("LabelTemplate.MandatoryBlockMissing", result.FirstError.Code);
        Assert.Contains("HazardWarning", result.FirstError.Message);
        Assert.Empty(await _fixture.DbContext.PharmacyLabelTemplates.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task ATemplateCarryingItsMandatorySetAndMore_IsSaved()
    {
        var result = await SaveTemplate().Handle(
            new SavePharmacyLabelTemplateCommand(
                null, "OP-1", "Outpatient prescription", "ملصق وصفة", PharmacyLabelClass.OutpatientPrescription, null,
                80m, 50m, LabelLanguageOrder.ArabicFirst,
                [
                    LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.Directions,
                    LabelBlock.PharmacyIdentity, LabelBlock.StorageLine, LabelBlock.CounselingLine,
                ],
                IsDefault: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var templates = await Templates().Handle(
            new PharmacyLabelTemplatesQuery(PharmacyLabelClass.OutpatientPrescription), CancellationToken.None);

        var template = Assert.Single(templates.Value);

        Assert.Equal(LabelLanguageOrder.ArabicFirst, template.LanguageOrder);
        Assert.True(template.IsDefault);
        Assert.Contains(LabelBlock.CounselingLine, template.Blocks);
        Assert.Contains(LabelBlock.Directions, template.MandatoryBlocks);
    }

    [Fact]
    public async Task OnlyOneTemplatePerClassAndFacility_IsTheDefault()
    {
        await SaveTemplate().Handle(
            new SavePharmacyLabelTemplateCommand(
                null, "UD-1", "Unit dose A", null, PharmacyLabelClass.InpatientUnitDose, null, 50m, 25m,
                LabelLanguageOrder.EnglishFirst,
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.LotAndExpiry], IsDefault: true),
            CancellationToken.None);

        await SaveTemplate().Handle(
            new SavePharmacyLabelTemplateCommand(
                null, "UD-2", "Unit dose B", null, PharmacyLabelClass.InpatientUnitDose, null, 50m, 25m,
                LabelLanguageOrder.EnglishFirst,
                [LabelBlock.PatientIdentifiers, LabelBlock.Barcode, LabelBlock.LotAndExpiry], IsDefault: true),
            CancellationToken.None);

        var templates = await _fixture.DbContext.PharmacyLabelTemplates.AsNoTracking().ToListAsync();

        Assert.Equal(2, templates.Count);
        Assert.Equal("UD-2", Assert.Single(templates.Where(t => t.IsDefault)).Code);
    }

    [Fact]
    public async Task PrintingRecordsWhoAndWhich_AndAPlainReprintNeedsNoReason()
    {
        var world = await BuildWorldAsync();

        var first = await Print().Handle(new RecordLabelPrintCommand(world.DispenseId, world.DispenseLineId), CancellationToken.None);

        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);

        var reprint = await Print().Handle(
            new RecordLabelPrintCommand(world.DispenseId, world.DispenseLineId, IsReprint: true, Copies: 2),
            CancellationToken.None);

        Assert.True(reprint.IsSuccess, reprint.IsFailure ? reprint.FirstError.Message : null);

        var history = await History().Handle(new LabelPrintHistoryQuery(world.DispenseId), CancellationToken.None);

        Assert.Equal(2, history.Value.Count);
        Assert.All(history.Value, r => Assert.Equal(PharmacyLabelClass.InpatientUnitDose, r.LabelClass));
        Assert.All(history.Value, r => Assert.Equal(_currentUser.UserId, r.PrintedByUserId));
        Assert.Equal(2, history.Value.Single(r => r.IsReprint).Copies);
    }

    [Fact]
    public async Task ReprintingAControlledLabel_NeedsACodedReason()
    {
        var world = await BuildWorldAsync(isControlled: true);

        var first = await Print().Handle(new RecordLabelPrintCommand(world.DispenseId, world.DispenseLineId), CancellationToken.None);

        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);

        var unjustified = await Print().Handle(
            new RecordLabelPrintCommand(world.DispenseId, world.DispenseLineId, IsReprint: true), CancellationToken.None);

        Assert.True(unjustified.IsFailure);
        Assert.Equal("Label.ReprintReasonRequired", unjustified.FirstError.Code);

        // Calling the second print a first print does not get it past the reason: the history decides.
        var disguised = await Print().Handle(
            new RecordLabelPrintCommand(world.DispenseId, world.DispenseLineId), CancellationToken.None);

        Assert.True(disguised.IsFailure);
        Assert.Equal("Label.ReprintReasonRequired", disguised.FirstError.Code);

        var justified = await Print().Handle(
            new RecordLabelPrintCommand(
                world.DispenseId, world.DispenseLineId, IsReprint: true,
                ReprintReasonItemId: world.ReprintReasonId, ReprintComment: "Printer jammed mid-run."),
            CancellationToken.None);

        Assert.True(justified.IsSuccess, justified.IsFailure ? justified.FirstError.Message : null);

        var reprints = await History().Handle(new LabelPrintHistoryQuery(world.DispenseId, ReprintsOnly: true), CancellationToken.None);
        var record = Assert.Single(reprints.Value);

        Assert.Equal(world.ReprintReasonId, record.ReprintReasonItemId);
        Assert.Equal("Printer jammed mid-run.", record.ReprintComment);
    }

    [Fact]
    public async Task AMismatchOnAControlledLabel_IsAHardStop()
    {
        var world = await BuildWorldAsync(isControlled: true);

        var result = await CheckScan().Handle(
            new CheckLabelScanQuery(world.DispenseLineId, "DSP-OTHER/01"), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        Assert.False(result.Value.Matches);
        Assert.Equal(LabelMismatchRisk.High, result.Value.Risk);
        Assert.True(result.Value.IsHardStop);
        Assert.Equal(PharmacyLabelClass.Controlled, result.Value.LabelClass);
        Assert.Contains(result.Value.Warnings, w => w.Contains("Stop", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AMismatchOnAnOrdinaryLabel_WarnsWithoutStopping()
    {
        var world = await BuildWorldAsync();

        var result = await CheckScan().Handle(
            new CheckLabelScanQuery(world.DispenseLineId, "DSP-OTHER/01"), CancellationToken.None);

        Assert.False(result.Value.Matches);
        Assert.Equal(LabelMismatchRisk.Low, result.Value.Risk);
        Assert.False(result.Value.IsHardStop);
    }

    [Fact]
    public async Task TheRightCode_Matches_WhateverTheScannerHandsBack()
    {
        var world = await BuildWorldAsync();

        var bare = await CheckScan().Handle(new CheckLabelScanQuery(world.DispenseLineId, "DSP-1/01"), CancellationToken.None);

        Assert.True(bare.Value.Matches);
        Assert.Equal("DSP-1/01", bare.Value.ExpectedSerial);
        Assert.False(bare.Value.IsHardStop);

        // A scanner that returns the whole GS1 element string resolves to the same line.
        var gs1 = await CheckScan().Handle(
            new CheckLabelScanQuery(world.DispenseLineId, "(01)05012345678900(17)270331(10)LOT-1(21)DSP-1/01"),
            CancellationToken.None);

        Assert.True(gs1.Value.Matches);
    }

    [Fact]
    public async Task AHighAlertMedication_IsAHardStopEvenOnAnOrdinaryClass()
    {
        var world = await BuildWorldAsync(isHighAlert: true);

        var result = await CheckScan().Handle(
            new CheckLabelScanQuery(world.DispenseLineId, "DSP-OTHER/01"), CancellationToken.None);

        // The class is an ordinary unit-dose label; the medicine is what raises the risk.
        Assert.Equal(PharmacyLabelClass.InpatientUnitDose, result.Value.LabelClass);
        Assert.Equal(LabelMismatchRisk.High, result.Value.Risk);
        Assert.True(result.Value.IsHardStop);
    }

    private sealed record World(Guid DispenseId, Guid DispenseLineId, Guid ReprintReasonId);

    /// <summary>One inpatient dispense of one line, and a reprint-reason catalogue item.</summary>
    private async Task<World> BuildWorldAsync(bool isControlled = false, bool isHighAlert = false)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var reasonCatalog = ClinicalCatalog.Create("reason-label-reprint", "Label reprint reasons", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(reasonCatalog);
        await db.SaveChangesAsync();

        var reason = ClinicalCatalogItem.Create(reasonCatalog.Id, "PRINTER-JAM", "Printer jammed or misprinted");
        db.ClinicalCatalogItems.Add(reason);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        db.AppUsers.Add(pharmacist);
        await db.SaveChangesAsync();

        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Ward", _clock.UtcNow, providerId: pharmacist.Id);
        db.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-A", "Main pharmacy");
        db.Warehouses.Add(warehouse);

        var category = ItemCategory.Create("PHARM", "Pharmaceuticals");
        var tablet = UnitOfMeasure.Create("TAB", "Tablet");
        db.ItemCategories.Add(category);
        db.UnitsOfMeasure.Add(tablet);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("LOC-IP", "Inpatient", PharmacyServiceType.Inpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("DRUG-1", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId);

        if (isControlled || isHighAlert)
        {
            concept.Update(
                "Morphine 10 mg", null, catalogs.DoseFormId, catalogs.RouteId, "10 mg",
                null, null, null, null,
                isControlled: isControlled, controlledCategoryItemId: isControlled ? catalogs.ControlledCategoryId : null,
                isHighAlert: isHighAlert, lasaGroupItemId: null,
                antimicrobialLevel: AntimicrobialRestrictionLevel.NotAntimicrobial, isHazardous: false,
                requiresRefrigeration: false, storageConditionItemId: null,
                isPediatricApplicable: false, isNeonatalApplicable: false, pregnancyCategoryItemId: null,
                requiresRenalAdjustment: false, requiresHepaticAdjustment: false, dosingNotes: null,
                medicationDefinitionId: null, standardCode: null, codingSystem: null,
                effectiveFrom: null, effectiveTo: null);
        }

        db.MedicationConcepts.Add(concept);

        var item = Item.Create("ITEM-1", "Morphine 10 mg", category.Id, tablet.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(
            concept.Id, "PROD-1", "Morphine", item.Id, 1m, dispensingUnitOfMeasureId: tablet.Id, isPreferred: true);
        db.MedicationProducts.Add(product);
        await db.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Morphine", "10 mg", MedicationRoute.Oral, "PRN",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Morphine 10 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, requestedQuantity: 1m);
        order.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();

        var dispense = Dispense.Create("DSP-1", order.Id, patient.Id, encounter.Id, location.Id, pharmacist.Id);
        dispense.BeginStockCommit(_clock.UtcNow);
        dispense.CompleteStockCommit(_clock.UtcNow, isComplete: true);
        db.Dispenses.Add(dispense);
        await db.SaveChangesAsync();

        var line = DispenseLine.Create(dispense.Id, concept.Id, product.Id, item.Id, 1m);
        db.DispenseLines.Add(line);
        await db.SaveChangesAsync();

        // A default template for the class this dispense will need.
        var labelClass = isControlled ? PharmacyLabelClass.Controlled : PharmacyLabelClass.InpatientUnitDose;

        await SaveTemplate().Handle(
            new SavePharmacyLabelTemplateCommand(
                null, "T-" + labelClass, labelClass.ToString(), null, labelClass, null, 50m, 25m,
                LabelLanguageOrder.EnglishFirst,
                [.. PharmacyLabelTemplate.MandatoryBlocks(labelClass)], IsDefault: true),
            CancellationToken.None);

        db.ChangeTracker.Clear();

        return new World(dispense.Id, line.Id, reason.Id);
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
