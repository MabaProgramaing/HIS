using GreenLand.Application.Features.Pharmacy.Cds;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Governed decision support (spec §17, §19; HIS-087): how loudly a finding is shown is a local
/// decision recorded as a version, a verification remembers which rules judged it, a knowledge
/// source that does not answer degrades the record instead of passing silently, and pharmacy can
/// ask the prescriber about an allergy without editing it.
/// </summary>
public class CdsGovernanceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private CdsRuleResolver Rules() => new(_fixture.DbContext);

    private SaveCdsRuleCommandHandler SaveRuleHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private CdsRulesQueryHandler RulesQueryHandler() => new(Rules(), _clock);

    private VerificationRuleEvaluationsQueryHandler EvaluationsHandler() => new(_fixture.DbContext);

    private RequestAllergyClarificationCommandHandler AllergyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private AllergyClarificationsQueryHandler AllergyQueryHandler() => new(_fixture.DbContext);

    private VerifyPharmacyOrderCommandHandler VerifyHandler(IDecisionSupportGateway? gateway = null) =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()),
            PharmacyTestData.Reservations(_fixture, _clock),
            gateway ?? PharmacyTestData.DecisionSupport(_fixture),
            Rules());

    // ---- The catalogue ------------------------------------------------------------------------

    [Fact]
    public async Task TheRules_FallBackToTheBuiltIn_AndAreVersionedRatherThanEdited()
    {
        var builtIn = await RulesQueryHandler().Handle(new CdsRulesQuery(), CancellationToken.None);

        Assert.Equal(12, builtIn.Value.Count);
        Assert.All(builtIn.Value, r => Assert.Equal("BuiltIn", r.ScopeSource));

        // Allergy and interaction interrupt by default; monitoring does not.
        Assert.True(builtIn.Value.Single(r => r.Kind == CdsRuleKind.Allergy).IsInterruptive);
        Assert.Equal(VerificationIssueSeverity.Contraindicated, builtIn.Value.Single(r => r.Kind == CdsRuleKind.Allergy).Severity);
        Assert.False(builtIn.Value.Single(r => r.Kind == CdsRuleKind.Monitoring).IsInterruptive);

        var first = await SaveRuleHandler().Handle(
            new SaveCdsRuleCommand(CdsRuleKind.Interaction, VerificationIssueSeverity.Contraindicated, IsInterruptive: true),
            CancellationToken.None);

        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var configured = await RulesQueryHandler().Handle(new CdsRulesQuery(), CancellationToken.None);
        var interaction = configured.Value.Single(r => r.Kind == CdsRuleKind.Interaction);

        Assert.Equal(VerificationIssueSeverity.Contraindicated, interaction.Severity);
        Assert.Equal("Enterprise", interaction.ScopeSource);
        Assert.Equal(1, interaction.Version);

        // A change on a later day supersedes rather than edits: the old row stays readable.
        _clock.UtcNow = _clock.UtcNow.AddDays(1);

        var second = await SaveRuleHandler().Handle(
            new SaveCdsRuleCommand(CdsRuleKind.Interaction, VerificationIssueSeverity.Monitor, IsInterruptive: false),
            CancellationToken.None);

        Assert.True(second.IsSuccess, second.IsFailure ? second.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var versions = await _fixture.DbContext.CdsRules.AsNoTracking()
            .Where(r => r.Kind == CdsRuleKind.Interaction)
            .OrderBy(r => r.Version)
            .ToListAsync();

        Assert.Equal(2, versions.Count);
        Assert.Equal(_clock.UtcNow.AddDays(-1).UtcDateTime.Date, versions[0].EffectiveTo!.Value.ToDateTime(TimeOnly.MinValue).Date);
        Assert.Equal(2, versions[1].Version);

        var now = await RulesQueryHandler().Handle(new CdsRulesQuery(), CancellationToken.None);
        Assert.Equal(2, now.Value.Single(r => r.Kind == CdsRuleKind.Interaction).Version);
    }

    [Fact]
    public void TheGovernedSeverity_RaisesAFindingButNeverQuietensOne()
    {
        // A hospital that treats interactions as contraindications means it for a pharmacist's own
        // finding too...
        Assert.Equal(
            VerificationIssueSeverity.Contraindicated,
            CdsRuleKinds.EffectiveSeverity(VerificationIssueSeverity.Monitor, VerificationIssueSeverity.Contraindicated));

        // ...but a quiet catalogue setting cannot silence what a pharmacist marked as serious.
        Assert.Equal(
            VerificationIssueSeverity.Contraindicated,
            CdsRuleKinds.EffectiveSeverity(VerificationIssueSeverity.Contraindicated, VerificationIssueSeverity.Informational));

        Assert.Equal(CdsRuleKind.Allergy, CdsRuleKinds.ForIssueType(VerificationIssueType.Allergy));
        Assert.Equal(CdsRuleKind.Interaction, CdsRuleKinds.ForIssueType(VerificationIssueType.DrugInteraction));
        Assert.Null(CdsRuleKinds.ForIssueType(VerificationIssueType.Other));
    }

    // ---- The signature ------------------------------------------------------------------------

    [Fact]
    public async Task AVerification_RecordsTheRulesThatJudgedIt_WithTheirVersions()
    {
        var world = await BuildWorldAsync();
        await SeedAlertAsync(world, ClinicalAlertType.DrugInteraction, ClinicalAlertSeverity.Warning, ruleVersion: 7);

        await SaveRuleHandler().Handle(
            new SaveCdsRuleCommand(CdsRuleKind.Interaction, VerificationIssueSeverity.Contraindicated, IsInterruptive: true),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var verified = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var evaluations = await EvaluationsHandler().Handle(
            new VerificationRuleEvaluationsQuery(verified.Value.Id), CancellationToken.None);

        var evaluation = Assert.Single(evaluations.Value);
        Assert.Equal(CdsRuleKind.Interaction, evaluation.Kind);

        // The clinical rule's own version, as the source reported it...
        Assert.Equal("7", evaluation.RuleVersion);

        // ...and the catalogue version that decided how loudly it was shown.
        Assert.Equal(1, evaluation.CdsRuleVersion);
        Assert.Equal(VerificationIssueSeverity.Contraindicated, evaluation.Severity);
        Assert.True(evaluation.WasInterruptive);

        var verification = await _fixture.DbContext.PharmacyVerifications.AsNoTracking()
            .SingleAsync(v => v.Id == verified.Value.Id);

        Assert.False(verification.DecisionSupportDegraded);
        Assert.Equal("7", verification.KnowledgeSourceVersion);
    }

    [Fact]
    public async Task WhenTheKnowledgeSourceDoesNotAnswer_TheVerificationIsDegraded_NotSilentlyClean()
    {
        var world = await BuildWorldAsync();

        var verified = await VerifyHandler(new TimingOutDecisionSupport()).Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var verification = await _fixture.DbContext.PharmacyVerifications.AsNoTracking()
            .SingleAsync(v => v.Id == verified.Value.Id);

        Assert.True(verification.DecisionSupportDegraded);
        Assert.Contains("did not answer", verification.DegradedReason);
        Assert.Null(verification.KnowledgeSourceVersion);

        // A source that answered and found nothing is a different fact, and reads as clean.
        var second = await AddOrderAsync(world);

        var clean = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(second, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        Assert.False((await _fixture.DbContext.PharmacyVerifications.AsNoTracking()
            .SingleAsync(v => v.Id == clean.Value.Id)).DecisionSupportDegraded);
    }

    [Fact]
    public async Task OverridingAGovernedHighSeverityFinding_NeedsACodedReason()
    {
        var world = await BuildWorldAsync();

        // The hospital treats a monitoring finding as contraindicated. A pharmacist who marked it
        // "monitor" is now overriding a contraindication, and that needs a reason.
        await SaveRuleHandler().Handle(
            new SaveCdsRuleCommand(CdsRuleKind.Monitoring, VerificationIssueSeverity.Contraindicated, IsInterruptive: true),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var refused = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(
                world.OrderId, 1, VerificationOutcome.Verified, null, false,
                [new VerificationIssueInput(
                    VerificationIssueType.MonitoringRequired, VerificationIssueSeverity.Monitor,
                    "Watch the level.", null, true, null, "Accepted")]),
            CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("PharmacyVerification.OverrideReasonRequired", refused.FirstError.Code);

        var reasonId = await SeedOverrideReasonAsync();

        var accepted = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(
                world.OrderId, 1, VerificationOutcome.Verified, null, false,
                [new VerificationIssueInput(
                    VerificationIssueType.MonitoringRequired, VerificationIssueSeverity.Monitor,
                    "Watch the level.", null, true, reasonId, "Accepted")]),
            CancellationToken.None);

        Assert.True(accepted.IsSuccess, accepted.IsFailure ? accepted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var issue = await _fixture.DbContext.VerificationIssues.AsNoTracking()
            .SingleAsync(i => i.PharmacyVerificationId == accepted.Value.Id);

        // Stored at the governed severity, with the rule that governed it named.
        Assert.Equal(VerificationIssueSeverity.Contraindicated, issue.Severity);
        Assert.Equal(reasonId, issue.OverrideReasonItemId);
        Assert.Equal("1", issue.RuleVersion);
    }

    // ---- Allergy clarification ------------------------------------------------------------------

    [Fact]
    public async Task AnAllergyClarification_AsksThePrescriber_WithoutEditingTheRecord()
    {
        var world = await BuildWorldAsync();

        var allergy = Allergy.Create(
            world.PatientId, AllergyCategory.Medication, "Penicillin", "Anaphylaxis", AllergySeverity.Severe,
            AllergyCriticality.High, AllergyVerificationStatus.Confirmed, world.PharmacistId, _clock.UtcNow);
        _fixture.DbContext.Allergies.Add(allergy);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var raised = await AllergyHandler().Handle(
            new RequestAllergyClarificationCommand(world.OrderId, allergy.Id), CancellationToken.None);

        Assert.True(raised.IsSuccess, raised.IsFailure ? raised.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var clarifications = await AllergyQueryHandler().Handle(
            new AllergyClarificationsQuery(world.OrderId), CancellationToken.None);

        var row = Assert.Single(clarifications.Value);
        Assert.Equal(allergy.Id, row.RelatedAllergyId);
        Assert.Equal("Penicillin", row.Allergen);
        Assert.Equal(ClarificationStatus.Open, row.Status);

        // The question names the allergen, the reaction and the medicine, so the prescriber can
        // answer without opening three screens.
        Assert.Contains("Penicillin", row.Question);
        Assert.Contains("Anaphylaxis", row.Question);
        Assert.Contains("Amoxicillin", row.Question);

        // The allergy itself is untouched: the EMR owns it.
        var unchanged = await _fixture.DbContext.Allergies.AsNoTracking().SingleAsync(a => a.Id == allergy.Id);
        Assert.Equal("Penicillin", unchanged.Allergen);
        Assert.Equal(AllergySeverity.Severe, unchanged.Severity);

        // One open question per allergy per order.
        var twice = await AllergyHandler().Handle(
            new RequestAllergyClarificationCommand(world.OrderId, allergy.Id), CancellationToken.None);

        Assert.Equal("Clarification.AlreadyOpen", twice.FirstError.Code);
    }

    [Fact]
    public async Task AnAllergyBelongingToAnotherPatient_IsRefused()
    {
        var world = await BuildWorldAsync();

        var other = Patient.Create(PersonName.Create("Other", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(other);
        await _fixture.DbContext.SaveChangesAsync();

        var allergy = Allergy.Create(
            other.Id, AllergyCategory.Medication, "Sulfa", "Rash", AllergySeverity.Moderate,
            AllergyCriticality.Low, AllergyVerificationStatus.Confirmed, world.PharmacistId, _clock.UtcNow);
        _fixture.DbContext.Allergies.Add(allergy);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await AllergyHandler().Handle(
            new RequestAllergyClarificationCommand(world.OrderId, allergy.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Allergy.WrongPatient", result.FirstError.Code);
    }

    // ---- Fixture ---------------------------------------------------------------------------------

    /// <summary>A knowledge source that never answers, which is the fact the record has to carry.</summary>
    private sealed class TimingOutDecisionSupport : IDecisionSupportGateway
    {
        public Task<DecisionSupportResult> EvaluateAsync(PharmacyOrder order, CancellationToken cancellationToken) =>
            Task.FromResult(DecisionSupportResult.Degraded(
                CdsKnowledgeSourceStatus.TimedOut, "The knowledge source did not answer within 5 seconds."));
    }

    private sealed record World(Guid OrderId, Guid PatientId, Guid EncounterId, Guid PharmacistId, Guid ConceptId, Guid MedicationOrderId);

    private async Task<World> BuildWorldAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pat@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);
        await _fixture.DbContext.SaveChangesAsync();

        var world = new World(Guid.Empty, patient.Id, encounter.Id, pharmacist.Id, concept.Id, Guid.Empty);

        var (orderId, medicationOrderId) = await AddOrderInternalAsync(world, location.Id);

        _fixture.DbContext.ChangeTracker.Clear();

        return world with { OrderId = orderId, MedicationOrderId = medicationOrderId };
    }

    private async Task<Guid> AddOrderAsync(World world)
    {
        var locationId = await _fixture.DbContext.PharmacyLocations.AsNoTracking().Select(l => l.Id).FirstAsync();
        var (orderId, _) = await AddOrderInternalAsync(world, locationId);
        _fixture.DbContext.ChangeTracker.Clear();
        return orderId;
    }

    private async Task<(Guid OrderId, Guid MedicationOrderId)> AddOrderInternalAsync(World world, Guid locationId)
    {
        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), world.PharmacistId, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, world.ConceptId);
        order.AssignToLocation(locationId);
        _fixture.DbContext.PharmacyOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();

        return (order.Id, medicationOrder.Id);
    }

    private async Task SeedAlertAsync(World world, ClinicalAlertType type, ClinicalAlertSeverity severity, int ruleVersion)
    {
        var alert = ClinicalAlert.Create(
            world.PatientId, type, severity, "Interaction with warfarin.", "EMR-CDS", ruleVersion,
            relatedEntityType: "MedicationOrder", relatedEntityId: world.MedicationOrderId);

        _fixture.DbContext.ClinicalAlerts.Add(alert);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> SeedOverrideReasonAsync()
    {
        var catalog = ClinicalCatalog.Create("reason-alert-override", "Alert Override Reasons", null, null);
        _fixture.DbContext.ClinicalCatalogs.Add(catalog);
        await _fixture.DbContext.SaveChangesAsync();

        var item = ClinicalCatalogItem.Create(catalog.Id, "CLINICALLY-APPROPRIATE", "Clinically appropriate for this patient");
        _fixture.DbContext.ClinicalCatalogItems.Add(item);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return item.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
