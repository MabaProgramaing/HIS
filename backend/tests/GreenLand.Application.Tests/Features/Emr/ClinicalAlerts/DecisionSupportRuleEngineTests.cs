using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.ClinicalAlerts.EventHandlers;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ClinicalAlerts;

/// <summary>
/// The prescribing rule engine (spec §61, §62). What matters is that the knowledge-base checks fire
/// when the pharmacy has entered a rule and stay silent when it has not — the system must never
/// invent an interaction, and it must never miss one that has been entered.
/// </summary>
public class DecisionSupportRuleEngineTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Patient _patient;
    private readonly AppUser _prescriber;
    private readonly Encounter _encounter;
    private readonly ClinicalCatalog _classCatalog;
    private readonly ClinicalCatalogItem _anticoagulants;
    private readonly ClinicalCatalogItem _nsaids;
    private readonly MedicationDefinition _warfarin;
    private readonly MedicationDefinition _ibuprofen;

    public DecisionSupportRuleEngineTests()
    {
        _patient = Patient.Create(PersonName.Create("Nour", "Kamal"), new DateOnly(1980, 5, 5), BiologicalSex.Female);
        _prescriber = AppUser.Create("dr.sami", "hash", PersonName.Create("Sami", "Odeh"), ContactInfo.Create("sami@example.com"));
        _encounter = Encounter.Create(_patient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow.AddDays(-1));

        _classCatalog = ClinicalCatalog.Create("therapeutic-class", "Therapeutic Classes", null, null, isSystem: true);
        _anticoagulants = ClinicalCatalogItem.Create(_classCatalog.Id, "ANTICOAGULANT", "Anticoagulants", null);
        _nsaids = ClinicalCatalogItem.Create(_classCatalog.Id, "ANALGESIC-NSAID", "NSAIDs", null);

        _warfarin = MedicationDefinition.Create(
            "WARF", "Warfarin", therapeuticClassItemId: _anticoagulants.Id, therapeuticClass: "Anticoagulants");
        _ibuprofen = MedicationDefinition.Create(
            "IBU", "Ibuprofen", therapeuticClassItemId: _nsaids.Id, therapeuticClass: "NSAIDs");

        _fixture.DbContext.Patients.Add(_patient);
        _fixture.DbContext.AppUsers.Add(_prescriber);
        _fixture.DbContext.Encounters.Add(_encounter);
        _fixture.DbContext.ClinicalCatalogs.Add(_classCatalog);
        _fixture.DbContext.ClinicalCatalogItems.AddRange(_anticoagulants, _nsaids);
        _fixture.DbContext.MedicationDefinitions.AddRange(_warfarin, _ibuprofen);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task NoInteractionIsInventedWhenTheKnowledgeBaseIsEmpty()
    {
        Prescribe(_warfarin, "5", 5m);
        var order = Prescribe(_ibuprofen, "400", 400m);
        Save();

        await Evaluate(order);

        Assert.DoesNotContain(Alerts(), alert => alert.AlertType == ClinicalAlertType.DrugInteraction);
    }

    [Fact]
    public async Task AClassLevelInteractionRuleFiresAndCarriesItsSource()
    {
        _fixture.DbContext.DrugInteractionRules.Add(DrugInteractionRule.Create(
            "Anticoagulants", "NSAIDs", ClinicalAlertSeverity.Critical,
            "Markedly increased risk of gastrointestinal bleeding.",
            "Hospital formulary 2026, pharmacy committee",
            leftTherapeuticClassItemId: _anticoagulants.Id,
            rightTherapeuticClassItemId: _nsaids.Id,
            management: "Avoid; if unavoidable, add gastric protection and monitor."));

        Prescribe(_warfarin, "5", 5m);
        var order = Prescribe(_ibuprofen, "400", 400m);
        Save();

        await Evaluate(order);

        var alert = Assert.Single(Alerts(), candidate => candidate.AlertType == ClinicalAlertType.DrugInteraction);
        Assert.Equal(ClinicalAlertSeverity.Critical, alert.Severity);
        Assert.Contains("gastrointestinal bleeding", alert.Message);
        Assert.Contains("Hospital formulary 2026", alert.Recommendation);
    }

    [Fact]
    public async Task AnInactiveRuleDoesNotFire()
    {
        var rule = DrugInteractionRule.Create(
            "Anticoagulants", "NSAIDs", ClinicalAlertSeverity.Critical, "Bleeding risk.", "Formulary",
            leftTherapeuticClassItemId: _anticoagulants.Id, rightTherapeuticClassItemId: _nsaids.Id);
        rule.Deactivate();
        _fixture.DbContext.DrugInteractionRules.Add(rule);

        Prescribe(_warfarin, "5", 5m);
        var order = Prescribe(_ibuprofen, "400", 400m);
        Save();

        await Evaluate(order);

        Assert.DoesNotContain(Alerts(), alert => alert.AlertType == ClinicalAlertType.DrugInteraction);
    }

    [Fact]
    public async Task ASecondDrugFromTheSameClassIsFlaggedWithoutAnyRule()
    {
        var otherNsaid = MedicationDefinition.Create(
            "DICLO", "Diclofenac", therapeuticClassItemId: _nsaids.Id, therapeuticClass: "NSAIDs");
        _fixture.DbContext.MedicationDefinitions.Add(otherNsaid);

        Prescribe(otherNsaid, "50", 50m);
        var order = Prescribe(_ibuprofen, "400", 400m);
        Save();

        await Evaluate(order);

        var alert = Assert.Single(Alerts(), candidate => candidate.AlertType == ClinicalAlertType.DuplicateTherapeuticClass);
        Assert.Contains("Diclofenac", alert.Message);
    }

    [Fact]
    public async Task ADoseAboveTheRecordedMaximumIsFlagged()
    {
        _fixture.DbContext.MedicationDoseRules.Add(MedicationDoseRule.Create(
            _ibuprofen.Id, "Ibuprofen", "mg", "BNF 2026", maxSingleDose: 400m));

        var order = Prescribe(_ibuprofen, "800", 800m);
        Save();

        await Evaluate(order);

        var alert = Assert.Single(Alerts(), candidate => candidate.AlertType == ClinicalAlertType.DoseOutOfRange);
        Assert.Contains("above the maximum single dose of 400 mg", alert.Message);
    }

    [Fact]
    public async Task AWeightBasedRuleUsesTheLatestRecordedWeight()
    {
        _fixture.DbContext.VitalSigns.Add(VitalSigns.Create(
            _patient.Id, _encounter.Id, _prescriber.Id, DateTimeOffset.UtcNow.AddHours(-2), weightKg: 12m));

        _fixture.DbContext.MedicationDoseRules.Add(MedicationDoseRule.Create(
            _ibuprofen.Id, "Ibuprofen", "mg", "Paediatric formulary", maxSingleDosePerKg: 10m));

        var order = Prescribe(_ibuprofen, "200", 200m);
        Save();

        await Evaluate(order);

        var alert = Assert.Single(Alerts(), candidate => candidate.AlertType == ClinicalAlertType.DoseOutOfRange);
        Assert.Contains("10 mg/kg", alert.Message);
        Assert.Contains("120", alert.Message);
    }

    [Fact]
    public async Task ADoseRuleForAnotherAgeBandIsIgnored()
    {
        // The patient is an adult; this rule is written for children.
        _fixture.DbContext.MedicationDoseRules.Add(MedicationDoseRule.Create(
            _ibuprofen.Id, "Ibuprofen", "mg", "Paediatric formulary", maxAgeYears: 12, maxSingleDose: 200m));

        var order = Prescribe(_ibuprofen, "400", 400m);
        Save();

        await Evaluate(order);

        Assert.DoesNotContain(Alerts(), alert => alert.AlertType == ClinicalAlertType.DoseOutOfRange);
    }

    [Fact]
    public async Task ACrossReactivityRuleTurnsARecordedAllergyIntoAWarningOnADifferentDrug()
    {
        var allergenCatalog = ClinicalCatalog.Create("allergen", "Allergens", null, null, isSystem: true);
        var penicillin = ClinicalCatalogItem.Create(allergenCatalog.Id, "PENICILLIN", "Penicillin", null);
        _fixture.DbContext.ClinicalCatalogs.Add(allergenCatalog);
        _fixture.DbContext.ClinicalCatalogItems.Add(penicillin);

        var cephalosporins = ClinicalCatalogItem.Create(_classCatalog.Id, "ANTIBIOTIC-CEPHALOSPORIN", "Cephalosporins", null);
        _fixture.DbContext.ClinicalCatalogItems.Add(cephalosporins);

        var cefazolin = MedicationDefinition.Create(
            "CEFA", "Cefazolin", therapeuticClassItemId: cephalosporins.Id, therapeuticClass: "Cephalosporins");
        _fixture.DbContext.MedicationDefinitions.Add(cefazolin);

        _fixture.DbContext.Allergies.Add(Allergy.Create(
            _patient.Id, AllergyCategory.Medication, "Penicillin", "Rash", AllergySeverity.Moderate,
            AllergyCriticality.Low, AllergyVerificationStatus.Confirmed, _prescriber.Id, DateTimeOffset.UtcNow,
            allergenItemId: penicillin.Id));

        _fixture.DbContext.AllergyCrossReactivityRules.Add(AllergyCrossReactivityRule.Create(
            penicillin.Id, "Penicillin", "Cephalosporins", ClinicalAlertSeverity.Warning,
            "Hospital antimicrobial policy 2026", therapeuticClassItemId: cephalosporins.Id,
            note: "Cross-reactivity is uncommon but the reaction history must be checked first."));

        var order = Prescribe(cefazolin, "1", 1m);
        Save();

        await Evaluate(order);

        var alert = Assert.Single(Alerts(), candidate => candidate.AlertType == ClinicalAlertType.AllergyCrossReactivity);
        Assert.Contains("Penicillin", alert.Message);
        Assert.Contains("antimicrobial policy", alert.Recommendation);

        // The plain name match must not fire here -- "Cefazolin" is nothing like "Penicillin".
        Assert.DoesNotContain(Alerts(), candidate => candidate.AlertType == ClinicalAlertType.AllergyWarning);
    }

    private MedicationOrder Prescribe(MedicationDefinition definition, string dose, decimal doseValue)
    {
        var order = MedicationOrder.Create(
            _patient.Id, _encounter.Id, definition.NameEn, dose, MedicationRoute.Oral, "BD",
            DateOnly.FromDateTime(DateTime.UtcNow), _prescriber.Id, MedicationSource.Inpatient,
            medicationDefinitionId: definition.Id, doseValue: doseValue);

        _fixture.DbContext.MedicationOrders.Add(order);

        return order;
    }

    private void Save()
    {
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task Evaluate(MedicationOrder order)
    {
        var handler = new MedicationOrderPrescribedClinicalAlertRuleHandler(_fixture.DbContext);

        await handler.Handle(
            new DomainEventNotification<MedicationOrderPrescribedDomainEvent>(
                new MedicationOrderPrescribedDomainEvent(order.Id, order.PatientId, order.EncounterId, order.MedicationName)),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private List<ClinicalAlert> Alerts() => [.. _fixture.DbContext.ClinicalAlerts];

    public void Dispose() => _fixture.Dispose();
}
