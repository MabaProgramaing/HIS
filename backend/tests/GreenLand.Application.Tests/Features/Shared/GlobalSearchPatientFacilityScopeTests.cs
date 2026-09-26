using GreenLand.Application.Features.Search;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// The palette's patient hits are as narrow as its order hits (HIS-219).
///
/// <para>
/// <b>The invariant the feature states about itself:</b> <i>"Facility-scoped through the module's own
/// cross-facility permission so a restricted storekeeper's palette is as narrow as their lists."</i> And the
/// scope is a real server-side control rather than a client hint — <c>SearchController</c> never accepts a
/// facility from the caller, so <c>GlobalSearchQuery.FacilityId</c> is set by the pipeline from the user's
/// permissions.
/// </para>
///
/// <para>
/// <b>What was wrong.</b> Eight providers receive that facility. <c>PharmacyOrderSearchProvider</c> narrows
/// correctly; <c>PatientMedicationProfileSearchProvider</c>, seventy lines below in the same file, kept any
/// patient for whom <b>any</b> pharmacy order existed anywhere. So a pharmacist without
/// <c>pharmacy:orders:cross-facility:read</c> got a palette whose ORDERS were correctly narrowed to their
/// facility and whose PATIENTS were not: three letters returned names and MRNs of patients whose only
/// pharmacy order was at another facility.
/// </para>
///
/// <para>
/// <b>Confidentiality was never the missing control, which is why this survived HIS-176.</b> That redaction
/// worked throughout — a restricted patient came back as a placeholder — but confidentiality level and
/// facility are <b>different axes</b>, and an ordinary patient at another facility was disclosed in full.
/// <see cref="AConfidentialPatientAtTheCallersOwnFacility_IsStillRedactedRatherThanFiltered"/> pins that both
/// controls now apply, independently.
/// </para>
/// </summary>
public class GlobalSearchPatientFacilityScopeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private readonly Guid _facilityA = Guid.NewGuid();
    private readonly Guid _facilityB = Guid.NewGuid();

    private Guid _locationA;
    private Guid _locationB;
    private Guid _prescriberId;

    /// <summary>
    /// The provider directly, because the defect is inside it — acceptance (d). A caller who may read
    /// confidential patients is deliberately NOT simulated here; the redaction test below supplies its own.
    /// </summary>
    private PatientMedicationProfileSearchProvider Provider() =>
        new(_fixture.DbContext, new FakeCurrentUserService { GrantedPermissions = [] });

    public GlobalSearchPatientFacilityScopeTests()
    {
        var warehouseA = Warehouse.Create("WH-A", "Warehouse A", facilityId: _facilityA);
        var warehouseB = Warehouse.Create("WH-B", "Warehouse B", facilityId: _facilityB);
        _fixture.DbContext.Warehouses.AddRange(warehouseA, warehouseB);

        var prescriber = AppUser.Create(
            "dr", "hash", PersonName.Create("Dee", "Doc"), ContactInfo.Create("dr@example.test"));
        _fixture.DbContext.AppUsers.Add(prescriber);
        _fixture.DbContext.SaveChanges();

        var locationA = PharmacyLocation.Create("PH-A", "Pharmacy A", PharmacyServiceType.Inpatient, warehouseA.Id);
        var locationB = PharmacyLocation.Create("PH-B", "Pharmacy B", PharmacyServiceType.Inpatient, warehouseB.Id);
        _fixture.DbContext.PharmacyLocations.AddRange(locationA, locationB);
        _fixture.DbContext.SaveChanges();

        _locationA = locationA.Id;
        _locationB = locationB.Id;
        _prescriberId = prescriber.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    /// <summary>
    /// A patient with one pharmacy order routed to the given location — or left unrouted when
    /// <paramref name="locationId"/> is null, which is the case the sibling provider deliberately keeps.
    /// </summary>
    private async Task<Patient> PatientWithOrderAsync(
        string lastName,
        Guid? locationId,
        PatientConfidentialityLevel confidentiality = PatientConfidentialityLevel.Normal)
    {
        var patient = Patient.Create(PersonName.Create("Test", lastName), new DateOnly(1990, 1, 1), BiologicalSex.Male);

        if (confidentiality != PatientConfidentialityLevel.Normal)
            patient.ClassifyConfidentiality(confidentiality);

        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", DateTimeOffset.UtcNow, providerId: _prescriberId);
        _fixture.DbContext.Encounters.Add(encounter);
        await _fixture.DbContext.SaveChangesAsync();

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Amoxicillin 500 mg", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), _prescriberId, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), DateTimeOffset.UtcNow);

        if (locationId is { } id)
            order.RouteToLocation(id, null, "test", DateTimeOffset.UtcNow);

        _fixture.DbContext.PharmacyOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return patient;
    }

    private async Task<IReadOnlyList<SearchHitDto>> SearchAsync(Guid? facilityId) =>
        await Provider().SearchAsync("test", facilityId, 20, CancellationToken.None);

    // ---- (a) the defect ------------------------------------------------------------------------------

    [Fact]
    public async Task ARestrictedCaller_SeesOnlyPatientsWithAnOrderAtTheirOwnFacility()
    {
        var mine = await PatientWithOrderAsync("Testmine", _locationA);
        var theirs = await PatientWithOrderAsync("Testtheirs", _locationB);

        // The control first: with no facility both are visible, so the assertion below is the narrowing
        // working rather than the search failing to match.
        var unscoped = await SearchAsync(null);
        Assert.Equal(2, unscoped.Count);

        var scoped = await SearchAsync(_facilityA);

        Assert.Equal(mine.Id, Assert.Single(scoped).Id);
        Assert.DoesNotContain(scoped, hit => hit.Id == theirs.Id);
    }

    [Fact]
    public async Task ANeighbouringFacilitysPatient_IsNotDisclosedByNameOrMrn()
    {
        // Stated as the disclosure rather than as a count, because the count is not what leaked. The MRN and
        // the family name are the two identifiers the hit carries, and both were being handed over.
        var theirs = await PatientWithOrderAsync("Testtheirs", _locationB);

        var scoped = await SearchAsync(_facilityA);

        Assert.Empty(scoped);
        Assert.DoesNotContain(scoped, hit => hit.Subtitle == theirs.Mrn);
        Assert.DoesNotContain(scoped, hit => hit.Title.Contains("Testtheirs", StringComparison.Ordinal));
    }

    // ---- (b) the unrestricted path must not regress --------------------------------------------------

    [Fact]
    public async Task ACallerHoldingTheCrossFacilityPermission_StillSeesEveryFacility()
    {
        // FacilityId is null exactly when the pipeline decided the caller may read across facilities, so a
        // null facility is the cross-facility case rather than an absence of information.
        await PatientWithOrderAsync("Testmine", _locationA);
        await PatientWithOrderAsync("Testtheirs", _locationB);

        var hits = await SearchAsync(null);

        Assert.Equal(2, hits.Count);
    }

    [Fact]
    public async Task AnUnroutedOrder_StillMakesItsPatientVisible_ToAScopedCaller()
    {
        // The clause copied from the sibling provider, and the reason it is there: a verified order not yet
        // routed to a location belongs to NO facility, so dropping those would hide unrouted work from
        // everybody rather than narrow anything. Both providers keep them, deliberately and identically.
        var unrouted = await PatientWithOrderAsync("Testunrouted", locationId: null);

        var scoped = await SearchAsync(_facilityA);

        Assert.Equal(unrouted.Id, Assert.Single(scoped).Id);
    }

    [Fact]
    public async Task APatientWithNoPharmacyOrderAtAll_IsNeverAHit()
    {
        // The palette is not a patient index -- the pre-existing rule, pinned because this task rewrote the
        // predicate that enforces it.
        var patient = Patient.Create(PersonName.Create("Test", "Testnoorder"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(await SearchAsync(_facilityA));
        Assert.Empty(await SearchAsync(null));
    }

    // ---- (c) confidentiality is a different axis, and both controls now apply -------------------------

    [Fact]
    public async Task AConfidentialPatientAtTheCallersOwnFacility_IsStillRedactedRatherThanFiltered()
    {
        // HIS-176's rule, unchanged: redacted rather than filtered out, because a hit that silently
        // disappears discloses the confidentiality by its absence to anybody who knew the order existed.
        var confidential = await PatientWithOrderAsync(
            "Testsecret", _locationA, PatientConfidentialityLevel.Restricted);

        var scoped = await SearchAsync(_facilityA);

        var hit = Assert.Single(scoped);

        Assert.Equal(confidential.Id, hit.Id);

        // Asserted by what the hit does NOT disclose rather than against the placeholder literal:
        // PharmacySearch.RedactedPatient is internal to GreenLand.Application and this project is not a
        // friend assembly, and pinning the exact wording would be a copy that drifts anyway. What matters is
        // that neither identifier survives, and that the row is still THERE.
        Assert.DoesNotContain("Testsecret", hit.Title, StringComparison.Ordinal);
        Assert.DoesNotContain(confidential.Mrn, hit.Title, StringComparison.Ordinal);
        Assert.Null(hit.Subtitle);
        Assert.Contains("Restricted", hit.Title, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AConfidentialPatientAtANOTHERFacility_IsFilteredByFacility_NotMerelyRedacted()
    {
        // The two axes composed, and the order matters: facility removes the row, so the placeholder does
        // not appear either. A redacted placeholder for a patient at another facility would still disclose
        // that somebody matching the term has an order somewhere.
        await PatientWithOrderAsync("Testsecret", _locationB, PatientConfidentialityLevel.Restricted);

        Assert.Empty(await SearchAsync(_facilityA));
    }

    public void Dispose() => _fixture.Dispose();
}
