using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Pickup;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// HIS-080's three storage rules can now be set through the medication-concept command surface (HIS-201).
///
/// <para>
/// <b>What was inert, and why it mattered.</b> <c>MedicationConcept.SetStorageRules</c> had exactly one
/// caller and it was in <c>tests/</c>, so <c>RequiresLightProtection</c>, <c>RequiresControlledAmbient</c>
/// and <c>MaxTransitMinutes</c> were false, false and null on every concept that has ever existed. The
/// consequence is not cosmetic: <c>ColdChainHandoff.ExceedsTransitAllowance</c> is
/// <c>MaxTransitMinutes is { } max &amp;&amp; MinutesOutOfStorage &gt; max</c>, so it was <b>false for every
/// hand-off ever recorded</b> — a screen reported "within allowance" for a vaccine that had sat out for
/// six hours. The existing <c>ColdChainTests</c> proved the logic by setting an allowance the application
/// itself could not set.
/// </para>
///
/// <para>
/// <b>Nothing downstream changed.</b> <c>ColdChainRules</c>, <c>ColdChainHandoff</c> and
/// <c>MedicationInstructionsFeature</c> are untouched; they become effective now that the rules can exist.
/// No clinical values are shipped — what a medicine's transit allowance should be is a pharmacy decision.
/// </para>
/// </summary>
public class MedicationConceptStorageRuleWiringTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private SaveMedicationConceptCommandHandler SaveHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private GetMedicationConceptQueryHandler DetailHandler() => new(_fixture.DbContext);

    private PharmacyTestData.Catalogs _catalogs = null!;

    public MedicationConceptStorageRuleWiringTests()
    {
        _catalogs = PharmacyTestData.SeedCatalogsAsync(_fixture).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// One place that knows the record's shape. Every field is named: the command has thirty-odd
    /// positional parameters and a test that counted commas would break on the next field anybody adds.
    /// </summary>
    private SaveMedicationConceptCommand Command(
        string code, int? maxTransitMinutes = null, bool? lightProtection = null, bool? controlledAmbient = null,
        Guid? id = null, bool requiresRefrigeration = true) =>
        new(
                Id: id,
                Code: code,
                GenericNameEn: "Influenza vaccine",
                GenericNameAr: null,
                DoseFormItemId: _catalogs.DoseFormId,
                DefaultRouteItemId: _catalogs.RouteId,
                StrengthDisplay: "0.5 mL",
                TherapeuticClassItemId: null,
                TherapeuticSubclassItemId: null,
                DefaultDoseUnitItemId: null,
                DispensingUnitOfMeasureId: null,
                IsControlled: false,
                ControlledCategoryItemId: null,
                IsHighAlert: false,
                LasaGroupItemId: null,
                AntimicrobialLevel: AntimicrobialRestrictionLevel.NotAntimicrobial,
                IsHazardous: false,
                RequiresRefrigeration: requiresRefrigeration,
                StorageConditionItemId: null,
                IsPediatricApplicable: false,
                IsNeonatalApplicable: false,
                PregnancyCategoryItemId: null,
                RequiresRenalAdjustment: false,
                RequiresHepaticAdjustment: false,
                DosingNotes: null,
                MedicationDefinitionId: null,
                StandardCode: null,
                CodingSystem: null,
                EffectiveFrom: null,
                EffectiveTo: null,
                Ingredients: null,
                RouteItemIds: null,
                Synonyms: null,
                LotSelectionRule: null,
                RequiresLightProtection: lightProtection,
                RequiresControlledAmbient: controlledAmbient,
                MaxTransitMinutes: maxTransitMinutes);

    private async Task<Guid> SaveConceptAsync(
        string code, bool? lightProtection = null, bool? controlledAmbient = null, int? maxTransitMinutes = null,
        Guid? id = null, bool requiresRefrigeration = true)
    {
        var result = await SaveHandler().Handle(
            Command(code, maxTransitMinutes, lightProtection, controlledAmbient, id, requiresRefrigeration),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    // ---- Acceptance 1: the transit allowance -----------------------------------------------------

    [Fact]
    public async Task AConceptSavedWithATransitAllowance_ReadsItBack()
    {
        var conceptId = await SaveConceptAsync("VAC-1", maxTransitMinutes: 120);

        var stored = _fixture.DbContext.MedicationConcepts.Single(c => c.Id == conceptId);
        Assert.Equal(120, stored.MaxTransitMinutes);

        var detail = await DetailHandler().Handle(new GetMedicationConceptQuery(conceptId), CancellationToken.None);
        Assert.Equal(120, detail.Value.MaxTransitMinutes);
    }

    [Fact]
    public async Task TheAllowanceQueryThatAlwaysReturnedNull_NowReturnsTheSavedValue()
    {
        // ColdChainRules.MaxTransitMinutesAsync is the bridge between the concept and the hand-off. Its
        // where clause requires `concept.MaxTransitMinutes != null`, so with the field unsettable it
        // matched nothing and returned null on every call.
        var conceptId = await SaveConceptAsync("VAC-1", maxTransitMinutes: 120);
        var dispenseId = await SeedDispenseAsync(conceptId);

        var allowance = await ColdChainRules.MaxTransitMinutesAsync(_fixture.DbContext, dispenseId, CancellationToken.None);

        Assert.Equal(120, allowance);
    }

    [Fact]
    public async Task AConceptThatStatesNoAllowance_StillYieldsNull()
    {
        // The control: the query returning 120 above has to be the saved value, not a constant.
        var conceptId = await SaveConceptAsync("VAC-2");
        var dispenseId = await SeedDispenseAsync(conceptId);

        Assert.Null(await ColdChainRules.MaxTransitMinutesAsync(_fixture.DbContext, dispenseId, CancellationToken.None));
    }

    [Theory]
    [InlineData(121, true)]
    [InlineData(120, false)]
    [InlineData(45, false)]
    public void AHandoffIsJudgedAgainstTheAllowance(int minutesOutOfStorage, bool expectedBreach)
    {
        // 120 exactly is within: the flag is "> max", and a boundary that flagged itself would make the
        // allowance mean 119.
        var handoff = ColdChainHandoff.Record(
            dispenseId: Guid.NewGuid(),
            pharmacyLocationId: Guid.NewGuid(),
            patientId: Guid.NewGuid(),
            packaging: ColdChainPackaging.InsulatedBagWithGelPack,
            minutesOutOfStorage: minutesOutOfStorage,
            maxTransitMinutes: 120,
            counselingProvided: true,
            handedOverByUserId: Guid.NewGuid(),
            handedOverAt: _clock.UtcNow);

        Assert.Equal(expectedBreach, handoff.ExceedsTransitAllowance);
    }

    // ---- Acceptance 2: light protection reaches the pickup instruction ---------------------------

    [Fact]
    public async Task AConceptSavedWithLightProtection_ProducesAPickupInstructionThatMentionsIt()
    {
        var conceptId = await SaveConceptAsync("VAC-1", lightProtection: true);
        var dispenseId = await SeedDispenseAsync(conceptId);

        var sheet = await new GetMedicationInstructionsQueryHandler(_fixture.DbContext)
            .Handle(new GetMedicationInstructionsQuery(dispenseId), CancellationToken.None);

        Assert.True(sheet.IsSuccess, sheet.IsFailure ? $"{sheet.FirstError.Code}: {sheet.FirstError.Message}" : null);

        var storage = Assert.Single(sheet.Value.Lines).StorageInstruction;

        Assert.NotNull(storage);
        Assert.Contains("light", storage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WithoutLightProtection_TheInstructionDoesNotMentionIt()
    {
        var conceptId = await SaveConceptAsync("VAC-2");
        var dispenseId = await SeedDispenseAsync(conceptId);

        var sheet = await new GetMedicationInstructionsQueryHandler(_fixture.DbContext)
            .Handle(new GetMedicationInstructionsQuery(dispenseId), CancellationToken.None);

        var storage = Assert.Single(sheet.Value.Lines).StorageInstruction;

        Assert.DoesNotContain("light", storage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    // ---- The save contract -----------------------------------------------------------------------

    [Fact]
    public async Task SavingAConceptWithoutMentioningTheStorageRules_LeavesThemAlone()
    {
        // The reason the three parameters are nullable rather than plain bools. This is a full-save
        // command that a form posts in its entirety, so a caller that does not yet know about these
        // fields would otherwise clear a rule somebody had deliberately set.
        var conceptId = await SaveConceptAsync("VAC-1", lightProtection: true, maxTransitMinutes: 120);

        await SaveConceptAsync("VAC-1", id: conceptId);

        var stored = _fixture.DbContext.MedicationConcepts.Single(c => c.Id == conceptId);

        Assert.True(stored.RequiresLightProtection);
        Assert.Equal(120, stored.MaxTransitMinutes);
    }

    [Fact]
    public async Task ChangingOneStorageRule_DoesNotResetTheOthers()
    {
        var conceptId = await SaveConceptAsync("VAC-1", lightProtection: true, maxTransitMinutes: 120);

        await SaveConceptAsync("VAC-1", id: conceptId, controlledAmbient: true);

        var stored = _fixture.DbContext.MedicationConcepts.Single(c => c.Id == conceptId);

        Assert.True(stored.RequiresControlledAmbient);
        Assert.True(stored.RequiresLightProtection);
        Assert.Equal(120, stored.MaxTransitMinutes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public void AnAllowanceOutsideTheDomainBound_IsRefusedByTheValidator(int minutes)
    {
        var command = Command("VAC-1", maxTransitMinutes: minutes);

        Assert.False(new SaveMedicationConceptCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void AnAllowanceInsideTheDomainBound_Passes()
    {
        // The boundary in both directions, since an off-by-one here would refuse a legitimate 1440.
        Assert.True(new SaveMedicationConceptCommandValidator().Validate(Command("VAC-1", 1)).IsValid);
        Assert.True(new SaveMedicationConceptCommandValidator().Validate(Command("VAC-1", 1440)).IsValid);
    }

    // ---- Fixture ---------------------------------------------------------------------------------

    /// <summary>A finalized single-line dispense of one concept — the shape ColdChainTests seeds.</summary>
    private async Task<Guid> SeedDispenseAsync(Guid conceptId)
    {
        var db = _fixture.DbContext;

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        var category = ItemCategory.Create("DRUG", "Drugs");
        var vial = UnitOfMeasure.Create("VIAL", "Vial");
        db.AddRange(organization, facility, warehouse, category, vial);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create("LOC-OP", "Outpatient", PharmacyServiceType.Outpatient, warehouse.Id);
        db.PharmacyLocations.Add(location);

        var item = Item.Create("VAC-ITEM", "Influenza vaccine", category.Id, vial.Id, type: ItemType.Drug);
        db.Items.Add(item);
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(
            conceptId, "VAC-A", "Fluvax", item.Id, 1m, dispensingUnitOfMeasureId: vial.Id, isPreferred: true);
        db.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-VAC", new DateOnly(2027, 3, 31));
        db.StockLots.Add(lot);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);

        // A real user row: SQLite enforces foreign keys in this fixture, and both the medication order
        // and the dispense reference one.
        var user = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pat@example.test"));
        db.AppUsers.Add(user);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Vaccination", "Main", _clock.UtcNow);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Influenza vaccine", "0.5 mL", MedicationRoute.IM, "Once",
            new DateOnly(2026, 6, 1), user.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var pharmacyOrder = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Influenza vaccine", MedicationRoute.IM,
            new DateOnly(2026, 6, 1), _clock.UtcNow, conceptId);
        pharmacyOrder.AssignToLocation(location.Id);
        db.PharmacyOrders.Add(pharmacyOrder);
        await db.SaveChangesAsync();

        var dispense = Dispense.Create(
            $"DSP-{Guid.NewGuid():N}"[..12], pharmacyOrder.Id, patient.Id, encounter.Id, location.Id, user.Id);
        dispense.BeginStockCommit(_clock.UtcNow);
        dispense.CompleteStockCommit(_clock.UtcNow, isComplete: true);
        db.Dispenses.Add(dispense);
        await db.SaveChangesAsync();

        var line = DispenseLine.Create(dispense.Id, conceptId, product.Id, item.Id, 1m, lot.Id);
        line.AllocateLots([new LotShare(lot.Id, 1m, 1, null, null)]);
        db.DispenseLines.Add(line);
        db.DispenseLineLotAllocations.AddRange(line.Allocations);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return dispense.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
