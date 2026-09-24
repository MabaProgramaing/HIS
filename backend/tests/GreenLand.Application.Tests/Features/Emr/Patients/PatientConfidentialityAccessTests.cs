using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;
using GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;
using GreenLand.Application.Features.Search;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

/// <summary>
/// A patient classified <c>Sensitive</c> or <c>Restricted</c> is read differently from a
/// <c>Normal</c> one — on <b>all three</b> read paths that return a patient (HIS-149).
///
/// <para>
/// Before this, the classification changed the name of an audit event and nothing else.
/// <c>GetPatientById</c> projected the whole chart and returned it either way; <c>SearchPatients</c>
/// had eight filters, none on the classification, and wrote no audit event at all; and the pharmacy
/// command palette returned name and MRN under <c>pharmacy:orders:read</c> with neither check nor
/// trail. The third is the one a partial fix forgets, because it is not reached through an EMR
/// permission and does not live in the EMR feature folder.
/// </para>
///
/// <para>
/// <b>Two different remedies, on purpose.</b> The chart read is <b>refused</b>; the two search paths
/// <b>redact</b>. A patient who cannot be found is looked up another way — a worse way, with fewer
/// controls on it — so a search hit stays visible and says what it is, while a chart that opened
/// half-empty would invite exactly that workaround.
/// </para>
/// </summary>
public class PatientConfidentialityAccessTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeAuditService _audit = new();
    private readonly Guid _userId = Guid.NewGuid();

    /// <summary>A caller holding the blanket read permission and <b>not</b> the confidential tier. Note the
    /// empty <c>GrantedPermissions</c> set rather than null: the fake's default is "holds everything", so a
    /// test that forgot this would pass while proving nothing.</summary>
    private FakeCurrentUserService WithoutTier() =>
        new() { UserId = _userId, GrantedPermissions = ["emr:patients:read", "pharmacy:orders:read"] };

    private FakeCurrentUserService WithTier() =>
        new() { UserId = _userId, GrantedPermissions = ["emr:patients:read", "pharmacy:orders:read", PatientDto.RestrictedPermissionCode] };

    private Patient SeedPatient(string first, string last, PatientConfidentialityLevel level)
    {
        var patient = Patient.Create(
            PersonName.Create(first, last), new DateOnly(1990, 1, 1), BiologicalSex.Female,
            confidentialityLevel: level);

        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return patient;
    }

    // ---- Path 1: the chart read is refused ---------------------------------------------------------

    [Theory]
    [InlineData(PatientConfidentialityLevel.Sensitive)]
    [InlineData(PatientConfidentialityLevel.Restricted)]
    public async Task OpeningAConfidentialChart_WithoutTheTier_IsRefused(PatientConfidentialityLevel level)
    {
        // Sensitive is tested alongside Restricted because it is the level the old code let through: it
        // picked a different audit event name and returned the identical chart.
        var patient = SeedPatient("Amina", "Haddad", level);

        var result = await new GetPatientByIdQueryHandler(_fixture.DbContext, _audit, WithoutTier())
            .Handle(new GetPatientByIdQuery(patient.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.RestrictedAccessDenied", result.FirstError.Code);
    }

    [Fact]
    public async Task ARefusedChartRead_IsItselfAudited()
    {
        // The event an information-governance team goes looking for is the refused attempt, not the
        // permitted one. DownloadEmployeeDocumentQueryHandler audits denials for the same reason.
        var patient = SeedPatient("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        await new GetPatientByIdQueryHandler(_fixture.DbContext, _audit, WithoutTier())
            .Handle(new GetPatientByIdQuery(patient.Id), CancellationToken.None);

        var recorded = Assert.Single(_audit.Events);
        Assert.Equal(ClinicalAuditEventTypes.SensitivePatientChartAccessed, recorded.EventType);
        Assert.Equal(AuditResults.Failure, recorded.Result);
        Assert.Equal(patient.Id, recorded.PatientId);
        Assert.Equal(_userId, recorded.ActorUserId);
    }

    [Fact]
    public async Task OpeningAConfidentialChart_WithTheTier_StillReturnsTheWholeChart()
    {
        // "Existing callers with the tier see exactly what they saw before" — the gate must not have
        // quietly become a redaction for everyone.
        var patient = SeedPatient("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var result = await new GetPatientByIdQueryHandler(_fixture.DbContext, _audit, WithTier())
            .Handle(new GetPatientByIdQuery(patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(patient.Mrn, result.Value.Mrn);
        Assert.Equal("Amina", result.Value.FirstName);

        var recorded = Assert.Single(_audit.Events);
        Assert.Equal(ClinicalAuditEventTypes.SensitivePatientChartAccessed, recorded.EventType);
        Assert.Equal(AuditResults.Success, recorded.Result);
    }

    [Fact]
    public async Task OpeningANormalChart_IsUnaffected_EvenWithoutTheTier()
    {
        var patient = SeedPatient("Amina", "Haddad", PatientConfidentialityLevel.Normal);

        var result = await new GetPatientByIdQueryHandler(_fixture.DbContext, _audit, WithoutTier())
            .Handle(new GetPatientByIdQuery(patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(patient.Mrn, result.Value.Mrn);

        var recorded = Assert.Single(_audit.Events);
        Assert.Equal(ClinicalAuditEventTypes.PatientChartViewed, recorded.EventType);
        Assert.Equal(AuditResults.Success, recorded.Result);
    }

    // ---- Path 2: search redacts rather than hides --------------------------------------------------

    private SearchPatientsQueryHandler Search(FakeCurrentUserService user) =>
        new(_fixture.DbContext, user, _audit);

    [Fact]
    public async Task AConfidentialPatient_StillAppearsInSearch_RatherThanVanishing()
    {
        // The load-bearing assertion of this whole task. Filtering the row out would have been the easier
        // fix and the wrong one: a patient who cannot be found is looked up another way.
        var patient = SeedPatient("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var result = await Search(WithoutTier())
            .Handle(new SearchPatientsQuery("Haddad", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var hit = Assert.Single(result.Value.Items);
        Assert.Equal(patient.Id, hit.Id);
    }

    [Fact]
    public async Task AConfidentialSearchHit_LosesItsIdentifiersAndItsLocation_ButKeepsTheNameTheSearcherTyped()
    {
        var patient = SeedPatient("Amina", "Haddad", PatientConfidentialityLevel.Sensitive);

        var result = await Search(WithoutTier())
            .Handle(new SearchPatientsQuery("Haddad", null), CancellationToken.None);

        var hit = Assert.Single(result.Value.Items);

        // Kept: withholding the name protects nothing, because the searcher supplied it.
        Assert.Equal("Haddad", hit.LastName);
        Assert.Equal("Amina", hit.FirstName);

        // Gone: the identifiers, and above all the location. For the case this classification exists for
        // — a staff member registered as a patient — the ward and bed are the leak, not the name.
        Assert.NotEqual(patient.Mrn, hit.Mrn);
        Assert.Contains("emr:patients:restricted:read", hit.Mrn);
        Assert.Equal(default, hit.DateOfBirth);
        Assert.False(hit.HasActiveAdmission);
        Assert.Null(hit.CurrentWardName);
        Assert.Null(hit.CurrentBedCode);
        Assert.Null(hit.LastEncounterAt);
    }

    [Fact]
    public async Task ANormalPatientOnTheSamePage_IsNotRedacted()
    {
        // Redaction has to be per row, not per page: one sensitive patient in the results must not blank
        // out everybody else's MRN.
        var normal = SeedPatient("Omar", "Haddad", PatientConfidentialityLevel.Normal);
        SeedPatient("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var result = await Search(WithoutTier())
            .Handle(new SearchPatientsQuery("Haddad", null), CancellationToken.None);

        Assert.Equal(2, result.Value.Items.Count);
        var hit = Assert.Single(result.Value.Items, item => item.Id == normal.Id);
        Assert.Equal(normal.Mrn, hit.Mrn);
    }

    [Fact]
    public async Task SearchWithTheTier_ReturnsTheRealDetails_AndWritesTheAuditEventItNeverHad()
    {
        // The half of the acceptance about the audit trail: this handler previously wrote nothing at all,
        // so a sensitive patient's MRN and current ward could be read with no record that it happened.
        var patient = SeedPatient("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var result = await Search(WithTier())
            .Handle(new SearchPatientsQuery("Haddad", null), CancellationToken.None);

        var hit = Assert.Single(result.Value.Items);
        Assert.Equal(patient.Mrn, hit.Mrn);

        var recorded = Assert.Single(_audit.Events);
        Assert.Equal(ClinicalAuditEventTypes.SensitivePatientChartAccessed, recorded.EventType);
        Assert.Equal(AuditResults.Success, recorded.Result);
        Assert.Equal(patient.Id, recorded.PatientId);
    }

    [Fact]
    public async Task SearchWithoutTheTier_WritesNoAuditEvent_BecauseNothingWasDisclosed()
    {
        // An audit trail of non-disclosures buries the disclosures inside it. ListGrievancesQueryHandler
        // draws the line in the same place.
        SeedPatient("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        await Search(WithoutTier()).Handle(new SearchPatientsQuery("Haddad", null), CancellationToken.None);

        Assert.Empty(_audit.Events);
    }

    [Fact]
    public async Task SearchingOnlyNormalPatients_WritesNoAuditEvent()
    {
        // Ordinary search must not start emitting an audit row per result page.
        SeedPatient("Omar", "Haddad", PatientConfidentialityLevel.Normal);

        await Search(WithTier()).Handle(new SearchPatientsQuery("Haddad", null), CancellationToken.None);

        Assert.Empty(_audit.Events);
    }

    // ---- Path 3: the pharmacy command palette ------------------------------------------------------

    private async Task<Guid> SeedPatientWithAPharmacyOrderAsync(string first, string last, PatientConfidentialityLevel level)
    {
        var patient = SeedPatient(first, last, level);

        // The provider only returns patients pharmacy holds an order for, so a patient alone proves
        // nothing — an order is what makes the row reachable at all. The prescriber, encounter, concept
        // and medication order are all real rows rather than invented ids: this fixture DOES enforce
        // foreign keys, which a first attempt with Guid.NewGuid() found out the hard way.
        var catalogs = await Tests.Features.Pharmacy.PharmacyTestData.SeedCatalogsAsync(_fixture);

        var prescriber = AppUser.Create("dr-" + last.ToLowerInvariant(), "hash", PersonName.Create("Dee", "Doc"), ContactInfo.Create($"{last.ToLowerInvariant()}@example.test"));
        _fixture.DbContext.AppUsers.Add(prescriber);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", DateTimeOffset.UtcNow, providerId: prescriber.Id);
        _fixture.DbContext.Encounters.Add(encounter);
        var concept = MedicationConcept.Create("PARA-500-" + last.ToUpperInvariant(), "Paracetamol 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(concept);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Paracetamol 500 mg", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), prescriber.Id, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.PharmacyOrders.Add(PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Paracetamol 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), DateTimeOffset.UtcNow, concept.Id));
        await _fixture.DbContext.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        return patient.Id;
    }

    [Fact]
    public async Task ThePalette_RedactsAConfidentialPatient_ForACallerWithoutTheTier()
    {
        var patientId = await SeedPatientWithAPharmacyOrderAsync("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var hits = await new PatientMedicationProfileSearchProvider(_fixture.DbContext, WithoutTier())
            .SearchAsync("Haddad", null, 10, CancellationToken.None);

        var hit = Assert.Single(hits);

        // Present, so the searcher is not sent looking elsewhere — but carrying neither name nor MRN.
        Assert.Equal(patientId, hit.Id);
        Assert.DoesNotContain("Amina", hit.Title);
        Assert.DoesNotContain("Haddad", hit.Title);
        Assert.Contains("emr:patients:restricted:read", hit.Title);
        Assert.Null(hit.Subtitle);
    }

    [Fact]
    public async Task ThePalette_ShowsAConfidentialPatient_ToACallerWithTheTier()
    {
        await SeedPatientWithAPharmacyOrderAsync("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var hits = await new PatientMedicationProfileSearchProvider(_fixture.DbContext, WithTier())
            .SearchAsync("Haddad", null, 10, CancellationToken.None);

        var hit = Assert.Single(hits);
        Assert.Equal("Amina Haddad", hit.Title);
        Assert.NotNull(hit.Subtitle);
    }

    [Fact]
    public async Task ThePalette_LeavesANormalPatientAlone()
    {
        await SeedPatientWithAPharmacyOrderAsync("Omar", "Haddad", PatientConfidentialityLevel.Normal);

        var hits = await new PatientMedicationProfileSearchProvider(_fixture.DbContext, WithoutTier())
            .SearchAsync("Haddad", null, 10, CancellationToken.None);

        var hit = Assert.Single(hits);
        Assert.Equal("Omar Haddad", hit.Title);
    }

    // ---- Path 4: the same palette, searched by medication instead of by patient (HIS-176) ----------
    //
    // The reason this path needed its own tests rather than inheriting path 3's: it is a DIFFERENT
    // provider, reached by a DIFFERENT search term, returning a hit built from the same two fields. After
    // HIS-149 the palette redacted a confidential patient when you typed their name and disclosed the same
    // patient's name and MRN when you typed their medication -- and the redaction above is what made that
    // look like a feature working correctly.

    [Fact]
    public async Task TheOrderPalette_RedactsAConfidentialPatient_ForACallerWithoutTheTier()
    {
        await SeedPatientWithAPharmacyOrderAsync("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        // Searched by MEDICATION, which is the route that leaked: the patient's name was never typed.
        var hits = await new PharmacyOrderSearchProvider(_fixture.DbContext, WithoutTier())
            .SearchAsync("Paracetamol", null, 10, CancellationToken.None);

        var hit = Assert.Single(hits);

        Assert.DoesNotContain("Amina", hit.Title);
        Assert.DoesNotContain("Haddad", hit.Title);
        Assert.Contains("emr:patients:restricted:read", hit.Title);

        // And the MRN is gone from the subtitle, which is where it was.
        Assert.NotNull(hit.Subtitle);
        Assert.DoesNotContain("MRN", hit.Subtitle);
    }

    [Fact]
    public async Task TheRedactedOrderHit_KeepsTheMedicationAndTheLink_BecauseOtherwiseItIsUseless()
    {
        // The deliberate deviation from path 3, asserted so it cannot be "tightened" into uselessness by
        // somebody who reads only the redaction. A title of nothing but the placeholder would make every
        // restricted patient's order the same row, and the searcher typed the medication.
        var patientId = await SeedPatientWithAPharmacyOrderAsync("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var hits = await new PharmacyOrderSearchProvider(_fixture.DbContext, WithoutTier())
            .SearchAsync("Paracetamol", null, 10, CancellationToken.None);

        var hit = Assert.Single(hits);

        Assert.Contains("Paracetamol", hit.Title);
        Assert.Equal($"/pharmacy/queue/{hit.Id}", hit.Route);

        // The hit is about the ORDER, so its id is the order's -- not the patient's.
        Assert.NotEqual(patientId, hit.Id);
    }

    [Fact]
    public async Task AConfidentialPatientsOrder_StillAppearsInTheOrderPalette_RatherThanVanishing()
    {
        await SeedPatientWithAPharmacyOrderAsync("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var withoutTier = await new PharmacyOrderSearchProvider(_fixture.DbContext, WithoutTier())
            .SearchAsync("Paracetamol", null, 10, CancellationToken.None);

        var withTier = await new PharmacyOrderSearchProvider(_fixture.DbContext, WithTier())
            .SearchAsync("Paracetamol", null, 10, CancellationToken.None);

        // Same row, same score, different title. A hit that disappeared would disclose the patient's
        // confidentiality by its absence, and one that ranked differently would do it by its position.
        Assert.Single(withoutTier);
        Assert.Single(withTier);
        Assert.Equal(withTier[0].Id, withoutTier[0].Id);
        Assert.Equal(withTier[0].Score, withoutTier[0].Score);
    }

    [Fact]
    public async Task TheOrderPalette_ShowsAConfidentialPatient_ToACallerWithTheTier()
    {
        await SeedPatientWithAPharmacyOrderAsync("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var hits = await new PharmacyOrderSearchProvider(_fixture.DbContext, WithTier())
            .SearchAsync("Paracetamol", null, 10, CancellationToken.None);

        var hit = Assert.Single(hits);
        Assert.Contains("Amina Haddad", hit.Title);
        Assert.Contains("Paracetamol", hit.Title);
    }

    [Fact]
    public async Task TheOrderPalette_LeavesANormalPatientAlone()
    {
        await SeedPatientWithAPharmacyOrderAsync("Omar", "Haddad", PatientConfidentialityLevel.Normal);

        var hits = await new PharmacyOrderSearchProvider(_fixture.DbContext, WithoutTier())
            .SearchAsync("Paracetamol", null, 10, CancellationToken.None);

        var hit = Assert.Single(hits);
        Assert.Contains("Omar Haddad", hit.Title);
        Assert.DoesNotContain("emr:patients:restricted:read", hit.Title);
    }

    [Fact]
    public async Task BothPalettePaths_UseTheSameRedactionSentence()
    {
        // The two paths are the reason this task exists, so what they say is asserted together: one label,
        // one promise. Two copies of the sentence would be the next way for them to disagree.
        await SeedPatientWithAPharmacyOrderAsync("Amina", "Haddad", PatientConfidentialityLevel.Restricted);

        var byPatient = await new PatientMedicationProfileSearchProvider(_fixture.DbContext, WithoutTier())
            .SearchAsync("Haddad", null, 10, CancellationToken.None);

        var byMedication = await new PharmacyOrderSearchProvider(_fixture.DbContext, WithoutTier())
            .SearchAsync("Paracetamol", null, 10, CancellationToken.None);

        var label = Assert.Single(byPatient).Title;

        Assert.StartsWith(label, Assert.Single(byMedication).Title);
    }

    // ---- The tier itself ---------------------------------------------------------------------------

    [Fact]
    public void TheNewPermissionTier_IsInTheSeededCatalogue()
    {
        // A permission code no administrator can grant is a permission nobody will ever hold, which would
        // turn all three paths above from "gated" into "permanently closed" — a gate nobody can pass is
        // how a hospital ends up sharing one account.
        Assert.Contains(
            IdentitySeeder.EmrPermissions,
            permission => permission.Code == PatientDto.RestrictedPermissionCode);
    }

    public void Dispose() => _fixture.Dispose();
}
