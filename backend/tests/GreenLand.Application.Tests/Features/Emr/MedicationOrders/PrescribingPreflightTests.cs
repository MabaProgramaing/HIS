using GreenLand.Application.Features.Emr.MedicationOrders;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.MedicationOrders;

/// <summary>
/// The prescribing preflight (spec §30, §86). What matters: the prescriber sees the formulary and
/// shortage verdicts pharmacy owns BEFORE signing, an unmapped medication says so instead of
/// pretending pharmacy can fulfil it, and the safety checks come from the same evaluator that
/// writes chart alerts -- so the two can never disagree.
/// </summary>
public class PrescribingPreflightTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Patient _patient;
    private readonly ClinicalCatalogItem _doseForm;
    private readonly ClinicalCatalogItem _route;
    private readonly ClinicalCatalogItem _reason;
    private readonly AppUser _user;

    public PrescribingPreflightTests()
    {
        _user = AppUser.Create("dr.huda", "hash", PersonName.Create("Huda", "Odeh"), ContactInfo.Create("huda@example.com"));
        _patient = Patient.Create(PersonName.Create("Huda", "Mansour"), new DateOnly(1985, 4, 4), BiologicalSex.Female);

        var catalog = ClinicalCatalog.Create("pharmacy-test", "Pharmacy Test", null, null, isSystem: true);
        _doseForm = ClinicalCatalogItem.Create(catalog.Id, "TAB", "Tablet", null);
        _route = ClinicalCatalogItem.Create(catalog.Id, "PO", "Oral", null);
        _reason = ClinicalCatalogItem.Create(catalog.Id, "SUPPLY", "Supply disruption", null);

        _fixture.DbContext.Patients.Add(_patient);
        _fixture.DbContext.AppUsers.Add(_user);
        _fixture.DbContext.ClinicalCatalogs.Add(catalog);
        _fixture.DbContext.ClinicalCatalogItems.AddRange(_doseForm, _route, _reason);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task ReportsFormularyStatusAndShortageBeforeSigning()
    {
        var definition = MedicationDefinition.Create("MERO", "Meropenem");
        var concept = MedicationConcept.Create("MERO-C", "Meropenem 1 g", _doseForm.Id, _route.Id);
        concept.LinkToPrescribingCatalog(definition.Id);

        _fixture.DbContext.MedicationDefinitions.Add(definition);
        _fixture.DbContext.MedicationConcepts.Add(concept);
        _fixture.DbContext.FormularyEntries.Add(FormularyEntry.Create(
            concept.Id, FormularyStatus.Restricted, new DateOnly(2026, 1, 1), requiresApproval: true));
        _fixture.DbContext.MedicationShortages.Add(MedicationShortage.Declare(
            concept.Id, ShortageSeverity.Critical, new DateOnly(2026, 8, 1), _reason.Id, _user.Id,
            DateTimeOffset.UtcNow, guidance: "Reserve for culture-proven resistant infections."));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPrescribingPreflightQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(
            new GetPrescribingPreflightQuery(_patient.Id, definition.Id, "Meropenem", 1000m, null, MedicationRoute.IV),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.ResolvesToPharmacyConcept);
        Assert.NotNull(result.Value.Formulary);
        Assert.Equal("Restricted", result.Value.Formulary!.Status);
        Assert.True(result.Value.Formulary.RequiresApproval);
        Assert.NotNull(result.Value.Shortage);
        Assert.Equal("Critical", result.Value.Shortage!.Severity);
        Assert.Contains("culture-proven", result.Value.Shortage.Guidance);
    }

    [Fact]
    public async Task AnUnmappedMedicationSaysPharmacyCannotResolveIt()
    {
        var definition = MedicationDefinition.Create("OBSCURE", "Obscuremycin");
        _fixture.DbContext.MedicationDefinitions.Add(definition);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPrescribingPreflightQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(
            new GetPrescribingPreflightQuery(_patient.Id, definition.Id, "Obscuremycin", null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.ResolvesToPharmacyConcept);
        Assert.Null(result.Value.Formulary);
    }

    [Fact]
    public async Task TheSafetyChecksRunBeforeTheOrderExists()
    {
        var encounter = Encounter.Create(_patient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _fixture.DbContext.MedicationOrders.Add(MedicationOrder.Create(
            _patient.Id, encounter.Id, "Warfarin", "5", MedicationRoute.Oral, "OD",
            DateOnly.FromDateTime(DateTime.UtcNow), _user.Id, MedicationSource.Inpatient));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPrescribingPreflightQueryHandler(_fixture.DbContext);

        // The prescriber is typing a second warfarin order; no order row exists for it yet.
        var result = await handler.Handle(
            new GetPrescribingPreflightQuery(_patient.Id, null, "Warfarin", 5m, null, MedicationRoute.Oral),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Findings, finding => finding.Type == nameof(ClinicalAlertType.DuplicateOrder));
    }

    [Fact]
    public async Task AFormularyEntryNoLongerInForceDoesNotSpeak()
    {
        var definition = MedicationDefinition.Create("OLD", "Oldmycin");
        var concept = MedicationConcept.Create("OLD-C", "Oldmycin 250 mg", _doseForm.Id, _route.Id);
        concept.LinkToPrescribingCatalog(definition.Id);

        _fixture.DbContext.MedicationDefinitions.Add(definition);
        _fixture.DbContext.MedicationConcepts.Add(concept);
        _fixture.DbContext.FormularyEntries.Add(FormularyEntry.Create(
            concept.Id, FormularyStatus.Formulary, new DateOnly(2020, 1, 1), effectiveTo: new DateOnly(2021, 1, 1)));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPrescribingPreflightQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(
            new GetPrescribingPreflightQuery(_patient.Id, definition.Id, "Oldmycin", null, null, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Formulary);
    }

    public void Dispose() => _fixture.Dispose();
}
