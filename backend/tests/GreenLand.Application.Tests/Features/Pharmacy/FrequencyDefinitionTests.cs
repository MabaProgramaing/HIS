using GreenLand.Application.Features.Pharmacy.DoseSafety;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The per-day dose limit, which HIS-088 built and could not evaluate (spec §20; HIS-105).
///
/// HIS-088's own note: frequency reached pharmacy as text, so "20 mg/kg/day" had nothing to divide
/// into. The limit sat there looking enforced. These tests are the proof that it now fires — and,
/// just as important, that it still refuses to guess when the frequency says nothing.
///
/// The arithmetic is deliberately set up so that <em>only</em> the frequency decides the outcome:
/// 500 mg into 70 kg is 7.14 mg/kg, comfortably inside the 10 mg/kg single-dose ceiling, whatever
/// the frequency. Four times a day is 28.6 mg/kg/day against a 20 limit; twice a day is 14.3.
/// </summary>
public class FrequencyDefinitionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();

    // ---- The domain arithmetic, which is where a wrong answer would come from ------------------

    [Fact]
    public void ThreeTimesADay_AndEveryEightHours_AgreeOnTheDaysTotal()
    {
        var itemId = Guid.CreateVersion7();

        // A pharmacist means different things by TID and Q8H -- one is "with meals", the other is
        // "round the clock" -- so the catalogue keeps them apart. A dose check only asks how many.
        Assert.Equal(3m, FrequencyDefinition.Create(itemId, 3, 24).AdministrationsPerDay);
        Assert.Equal(3m, FrequencyDefinition.Create(itemId, 1, 8).AdministrationsPerDay);

        Assert.Equal(8m, FrequencyDefinition.Create(itemId, 3, 24).IntervalHours);
        Assert.Equal(8m, FrequencyDefinition.Create(itemId, 1, 8).IntervalHours);
    }

    [Fact]
    public void AWeeklyFrequency_IsASeventhOfADay_NotOnceADay()
    {
        var weekly = FrequencyDefinition.Create(Guid.CreateVersion7(), 1, 24 * 7);

        // Rounding this up to 1 would overstate a weekly order's daily total sevenfold. "Safe" and
        // wrong: a limit that fires on every methotrexate order is a limit nobody reads.
        Assert.Equal(Math.Round(1m / 7m, 6), weekly.AdministrationsPerDay);
        Assert.Equal(168m, weekly.IntervalHours);
    }

    [Fact]
    public void AsNeeded_IsBoundedByItsCeilingOrByNothingAtAll()
    {
        var bounded = FrequencyDefinition.Create(Guid.CreateVersion7(), 1, 24, isAsNeeded: true, maxAdministrationsPerDay: 6);
        var unbounded = FrequencyDefinition.Create(Guid.CreateVersion7(), 1, 24, isAsNeeded: true);

        Assert.Equal(6m, bounded.AdministrationsPerDay);

        // No ceiling means no evaluable day's total. Null, not the cycle's own rate: a PRN order is
        // not "once daily" just because nobody wrote down the maximum.
        Assert.Null(unbounded.AdministrationsPerDay);
        Assert.Null(unbounded.IntervalHours);
    }

    [Fact]
    public void ACyclicPatternIsRecorded_ButDoesNotDiluteThePerDayRate()
    {
        var sevenOnSevenOff = FrequencyDefinition.Create(Guid.CreateVersion7(), 2, 24, cycleDaysOn: 7, cycleDaysOff: 7);

        Assert.Equal(7, sevenOnSevenOff.CycleDaysOn);
        Assert.Equal(7, sevenOnSevenOff.CycleDaysOff);

        // Averaging 2/day across the rest days would read as 1/day and let a dose through at twice
        // the ceiling on every day it is actually given. A per-day limit is about a day of treatment.
        Assert.Equal(2m, sevenOnSevenOff.AdministrationsPerDay);
    }

    [Fact]
    public void TheThingsAFrequencyCannotBe_AreRefused()
    {
        var itemId = Guid.CreateVersion7();

        Assert.Throws<ArgumentOutOfRangeException>(() => FrequencyDefinition.Create(itemId, 0, 24));
        Assert.Throws<ArgumentOutOfRangeException>(() => FrequencyDefinition.Create(itemId, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => FrequencyDefinition.Create(itemId, 49, 24));
        Assert.Throws<ArgumentException>(() => FrequencyDefinition.Create(Guid.Empty, 1, 24));

        // A ceiling only means something for PRN; on a schedule the schedule is the ceiling.
        Assert.Throws<ArgumentException>(() => FrequencyDefinition.Create(itemId, 1, 24, maxAdministrationsPerDay: 4));

        // Days off without days on is half a cycle.
        Assert.Throws<ArgumentException>(() => FrequencyDefinition.Create(itemId, 1, 24, cycleDaysOff: 7));
    }

    // ---- The check itself, driven off the catalogue rather than a typed-in number ---------------

    [Fact]
    public async Task FourTimesADay_ExceedsThePerDayLimit_ThatTwiceADayIsInsideOf()
    {
        var world = await BuildWorldAsync(defineFrequency: true, withFrequencyItem: true, administrationsPerCycle: 4, cycleHours: 24);

        var exceeded = await CheckAsync(world);
        Assert.Equal(DoseCheckOutcome.Exceeded, exceeded.Outcome);
        Assert.Equal(28.572m, exceeded.PerKgPerDay);

        // Same order, same dose, same patient: only the frequency changes, and that is the point.
        var definition = await _fixture.DbContext.FrequencyDefinitions.SingleAsync();
        definition.Update(2, 24);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var within = await CheckAsync(world);
        Assert.Equal(DoseCheckOutcome.Within, within.Outcome);
        Assert.Equal(14.286m, within.PerKgPerDay);
    }

    /// <summary>
    /// The decision this task had to make, recorded as a test: an order whose frequency a dose check
    /// cannot read is neither refused nor waved through. It reports that it could not be evaluated,
    /// and the unmapped report lists it. Assuming "once daily" would turn a missing check into a
    /// passing one, which is the only outcome here that could hurt somebody.
    /// </summary>
    [Fact]
    public async Task AnOrderWithNoFrequencyItem_ReportsThatItCannotBeEvaluated()
    {
        var result = await CheckWithFrequencyAsync(administrationsPerCycle: null, cycleHours: null);

        Assert.Equal(DoseCheckOutcome.CannotEvaluate, result.Outcome);
        Assert.Null(result.PerKgPerDay);
    }

    [Fact]
    public async Task AnItemWithNoDefinition_AlsoCannotBeEvaluated()
    {
        var world = await BuildWorldAsync(defineFrequency: false, withFrequencyItem: true);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);

        Assert.Null(await DoseCalculationService.DosesPerDayFromFrequencyAsync(
            _fixture.DbContext, order, CancellationToken.None));
    }

    [Fact]
    public async Task AnExplicitFigure_StillWins_BecauseNoCatalogueDescribesEveryRegimen()
    {
        var world = await BuildWorldAsync(defineFrequency: true, withFrequencyItem: true, administrationsPerCycle: 2, cycleHours: 24);

        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);
        var fromCatalogue = await DoseCalculationService.DosesPerDayFromFrequencyAsync(
            _fixture.DbContext, order, CancellationToken.None);

        Assert.Equal(2m, fromCatalogue);

        // What the handler does with an override: the request's value replaces the catalogue's.
        var check = DoseCalculationFormulas.PaediatricCheck(
            doseMg: 500m, weightKg: 70m, dosesPerDay: 4m,
            maxPerKg: 10m, maxPerKgPerDay: 20m, maxSingleDose: 2000m);

        Assert.Equal(DoseCheckOutcome.Exceeded, check.Outcome);
    }

    // ---- The report ---------------------------------------------------------------------------

    [Fact]
    public async Task TheUnmappedReport_NamesEachOrderAndWhyItCannotBeRead()
    {
        // Three orders, one of each reason, plus one that is fully defined and must not appear.
        var world = await BuildWorldAsync(defineFrequency: true, withFrequencyItem: true, administrationsPerCycle: 2, cycleHours: 24);

        var undefinedItem = await AddFrequencyItemAsync("AC", "Before meals");
        var prnItem = await AddFrequencyItemAsync("PRN", "As needed");
        _fixture.DbContext.FrequencyDefinitions.Add(
            FrequencyDefinition.Create(prnItem, 1, 24, isAsNeeded: true));

        var noItem = await AddOrderAsync(world, frequencyItemId: null);
        var undefined = await AddOrderAsync(world, frequencyItemId: undefinedItem);
        var prn = await AddOrderAsync(world, frequencyItemId: prnItem);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new UnmappedFrequencyQueryHandler(_fixture.DbContext)
            .Handle(new UnmappedFrequencyQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        var rows = result.Value.Items;

        Assert.Equal(3, result.Value.TotalCount);
        Assert.DoesNotContain(rows, r => r.PharmacyOrderId == world.OrderId);

        Assert.Equal(
            UnmappedFrequencyReason.NoFrequencyItem,
            rows.Single(r => r.PharmacyOrderId == noItem).Reason);

        // The code is carried so a reader can see which catalogue item needs defining, not just that
        // one does.
        var undefinedRow = rows.Single(r => r.PharmacyOrderId == undefined);
        Assert.Equal(UnmappedFrequencyReason.NoDefinition, undefinedRow.Reason);
        Assert.Equal("AC", undefinedRow.FrequencyCode);

        Assert.Equal(
            UnmappedFrequencyReason.AsNeededWithoutACeiling,
            rows.Single(r => r.PharmacyOrderId == prn).Reason);
    }

    // ---- fixture -------------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId, Guid PatientId, Guid EncounterId, Guid ConceptId, Guid MedicationOrderId,
        Guid FrequencyCatalogId, Guid PrescriberId);

    private async Task<DoseCheckResult> CheckWithFrequencyAsync(int? administrationsPerCycle, int? cycleHours)
    {
        var world = await BuildWorldAsync(
            defineFrequency: administrationsPerCycle is not null,
            withFrequencyItem: administrationsPerCycle is not null,
            administrationsPerCycle: administrationsPerCycle ?? 1,
            cycleHours: cycleHours ?? 24);

        return await CheckAsync(world);
    }

    private async Task<DoseCheckResult> CheckAsync(World world)
    {
        var order = await _fixture.DbContext.PharmacyOrders.AsNoTracking().SingleAsync(o => o.Id == world.OrderId);

        var dosesPerDay = await DoseCalculationService.DosesPerDayFromFrequencyAsync(
            _fixture.DbContext, order, CancellationToken.None);

        return DoseCalculationFormulas.PaediatricCheck(
            doseMg: order.DoseValue,
            weightKg: 70m,
            dosesPerDay: dosesPerDay,
            maxPerKg: 10m,
            maxPerKgPerDay: 20m,
            maxSingleDose: 2000m);
    }

    private async Task<Guid> AddFrequencyItemAsync(string code, string nameEn)
    {
        var catalogId = await _fixture.DbContext.ClinicalCatalogs.AsNoTracking()
            .Where(c => c.Code == "frequency")
            .Select(c => c.Id)
            .FirstAsync();

        var item = ClinicalCatalogItem.Create(catalogId, code, nameEn);
        _fixture.DbContext.ClinicalCatalogItems.Add(item);
        await _fixture.DbContext.SaveChangesAsync();

        return item.Id;
    }

    private async Task<Guid> AddOrderAsync(World world, Guid? frequencyItemId)
    {
        // One pharmacy order per medication order: the column is unique, and it is the clinical
        // order that pharmacy is answering.
        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, "Vancomycin", "500 mg", MedicationRoute.IV, "BD",
            new DateOnly(2026, 6, 1), world.PrescriberId, MedicationSource.Inpatient,
            frequencyItemId: frequencyItemId);

        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, "Vancomycin 500 mg",
            MedicationRoute.IV, new DateOnly(2026, 6, 1), _clock.UtcNow, world.ConceptId,
            doseDisplay: "500 mg", doseValue: 500m, frequencyItemId: frequencyItemId);

        _fixture.DbContext.PharmacyOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();

        return order.Id;
    }

    private async Task<World> BuildWorldAsync(
        bool defineFrequency,
        bool withFrequencyItem,
        int administrationsPerCycle = 2,
        int cycleHours = 24)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var prescriber = AppUser.Create("prescriber", "hash", PersonName.Create("Dr", "Presc"), ContactInfo.Create("prescriber@example.test"));
        db.AppUsers.Add(prescriber);

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-3), providerId: prescriber.Id);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        // A test may build two worlds to compare two frequencies; the catalogue's code is unique, so
        // the second one reuses the first's.
        var frequencyCatalog = await db.ClinicalCatalogs.FirstOrDefaultAsync(c => c.Code == "frequency");

        if (frequencyCatalog is null)
        {
            frequencyCatalog = ClinicalCatalog.Create("frequency", "Medication Frequencies", "تكرار الجرعات", null, isSystem: true);
            db.ClinicalCatalogs.Add(frequencyCatalog);
            await db.SaveChangesAsync();
        }

        Guid? frequencyItemId = null;

        if (withFrequencyItem)
        {
            var item = ClinicalCatalogItem.Create(frequencyCatalog.Id, "TEST-FREQ", "Test frequency");
            db.ClinicalCatalogItems.Add(item);
            await db.SaveChangesAsync();

            frequencyItemId = item.Id;

            if (defineFrequency)
            {
                db.FrequencyDefinitions.Add(
                    FrequencyDefinition.Create(item.Id, administrationsPerCycle, cycleHours));
                await db.SaveChangesAsync();
            }
        }

        var concept = MedicationConcept.Create("VANC-500", "Vancomycin", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Vancomycin", "500 mg", MedicationRoute.IV, "BD", new DateOnly(2026, 6, 1),
            prescriber.Id, MedicationSource.Inpatient, frequencyItemId: frequencyItemId);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Vancomycin 500 mg", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id, doseDisplay: "500 mg", doseValue: 500m,
            frequencyItemId: frequencyItemId);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            order.Id, patient.Id, encounter.Id, concept.Id, medicationOrder.Id, frequencyCatalog.Id, prescriber.Id);
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
