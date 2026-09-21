using GreenLand.Application.Features.Pharmacy.PatientProfile;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The patient medication profile (HIS-065): one read unions the orders, verifications,
/// clarifications, interventions and the rest into a timeline newest-first, filtered by kind and
/// date and paged; the flags are read from the EMR record and the open orders; an order still in
/// the pipeline is listed for "open in queue".
/// </summary>
public class PatientMedicationProfileTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 10, 8, 0, 0, TimeSpan.Zero));

    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    private GetPatientMedicationProfileQueryHandler Handler() =>
        new(_fixture.DbContext, _clock, Options.Create(new PharmacyOptions()), _currentUser);

    [Fact]
    public async Task Profile_UnionsEveryKind_NewestFirst_WithFlagsAndPendingOrders()
    {
        var world = await SeedAsync();

        var result = await Handler().Handle(new GetPatientMedicationProfileQuery(world.PatientId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        var profile = result.Value;

        Assert.Equal("Test Patient", profile.PatientName);
        Assert.Equal(["Penicillin (Severe)"], profile.Flags.ActiveAllergies);
        Assert.Equal("AllergyWarning", Assert.Single(profile.Flags.ActiveAlerts).AlertType);
        Assert.Equal(["Morphine 10 mg"], profile.Flags.ControlledMedications);
        Assert.Equal(["Morphine 10 mg"], profile.Flags.HighAlertMedications);
        Assert.Empty(profile.Flags.RestrictedAntimicrobials);
        Assert.True(profile.Flags.DecisionSupportUnavailable); // no rules seeded, said out loud

        // The dispensed amoxicillin is done; the morphine is still pending.
        var pending = Assert.Single(profile.PendingOrders);
        Assert.Equal(world.MorphineOrderId, pending.Id);
        Assert.False(pending.IsVerifiedForCurrentVersion);
        Assert.Equal(1, pending.OpenClarificationCount);

        var timeline = profile.Timeline;
        Assert.Equal(6, timeline.TotalCount);
        Assert.Equal(
            ["intervention", "clarification", "order", "verification", "order", "order"], // 10th: 07:45, 07:30, 07:00; 9th: 10:00, 09:00; 1st
            timeline.Items.Select(e => e.Kind));
        Assert.True(timeline.Items.Zip(timeline.Items.Skip(1)).All(pair => pair.First.OccurredAt >= pair.Second.OccurredAt));
        Assert.Equal($"/pharmacy/queue/{world.AmoxicillinOrderId}", timeline.Items.Single(e => e.Kind == "verification").Route);
        Assert.Equal("Verified", timeline.Items.Single(e => e.Kind == "verification").Status);
    }

    [Fact]
    public async Task Profile_FiltersByKindAndDate_AndPages()
    {
        var world = await SeedAsync();

        var orders = (await Handler().Handle(
            new GetPatientMedicationProfileQuery(world.PatientId, Kinds: ["order"], PageSize: 2), CancellationToken.None)).Value.Timeline;
        Assert.Equal(3, orders.TotalCount);
        Assert.Equal(2, orders.Items.Count);
        Assert.All(orders.Items, e => Assert.Equal("order", e.Kind));

        var secondPage = (await Handler().Handle(
            new GetPatientMedicationProfileQuery(world.PatientId, Kinds: ["order"], PageNumber: 2, PageSize: 2), CancellationToken.None)).Value.Timeline;
        Assert.Single(secondPage.Items);

        // Only what happened on the 9th: the old order from the 1st is out.
        var window = (await Handler().Handle(
            new GetPatientMedicationProfileQuery(world.PatientId, FromDate: new DateOnly(2026, 6, 9), ToDate: new DateOnly(2026, 6, 9)), CancellationToken.None)).Value.Timeline;
        Assert.DoesNotContain(window.Items, e => e.Title == "Old paracetamol");
        Assert.Contains(window.Items, e => e.Kind == "verification");
    }

    [Fact]
    public async Task Profile_OfAnUnknownPatient_IsNotFound()
    {
        var result = await Handler().Handle(new GetPatientMedicationProfileQuery(Guid.NewGuid()), CancellationToken.None);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    // ---- Seeding --------------------------------------------------------------------------------

    private sealed record World(Guid PatientId, Guid AmoxicillinOrderId, Guid MorphineOrderId);

    private async Task<World> SeedAsync()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        _fixture.DbContext.AppUsers.Add(pharmacist);
        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var amoxicillin = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        var morphine = MedicationConcept.Create(
            "MORPH-10", "Morphine 10 mg", catalogs.DoseFormId, catalogs.RouteId,
            isControlled: true, controlledCategoryItemId: catalogs.ControlledCategoryId, isHighAlert: true);
        var paracetamol = MedicationConcept.Create("PARA-500", "Paracetamol 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.AddRange(amoxicillin, morphine, paracetamol);

        _fixture.DbContext.Allergies.Add(Allergy.Create(
            patient.Id, AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Severe, AllergyCriticality.High,
            AllergyVerificationStatus.Confirmed, pharmacist.Id, _clock.UtcNow));
        _fixture.DbContext.ClinicalAlerts.Add(ClinicalAlert.Create(
            patient.Id, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical, "Penicillin allergy on file", "AllergyWarningRule", 1));
        await _fixture.DbContext.SaveChangesAsync();

        // 1 June: an old paracetamol order, since dispensed. 9 June: amoxicillin, verified. 10 June: morphine, pending with a clarification.
        var old = await AddOrderAsync(patient.Id, encounter.Id, pharmacist.Id, "Old paracetamol", paracetamol.Id, new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero), requested: 10m);
        old.MarkReadyForPreparation(new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.Zero));
        old.RecordDispensed(10m, new DateTimeOffset(2026, 6, 1, 11, 0, 0, TimeSpan.Zero));

        var amox = await AddOrderAsync(patient.Id, encounter.Id, pharmacist.Id, "Amoxicillin 500 mg", amoxicillin.Id, new DateTimeOffset(2026, 6, 9, 9, 0, 0, TimeSpan.Zero), requested: 1m);
        _fixture.DbContext.PharmacyVerifications.Add(PharmacyVerification.Create(
            amox.Id, 1, pharmacist.Id, VerificationOutcome.Verified, new DateTimeOffset(2026, 6, 9, 10, 0, 0, TimeSpan.Zero)));
        amox.MarkReadyForPreparation(new DateTimeOffset(2026, 6, 9, 10, 0, 0, TimeSpan.Zero));
        amox.RecordDispensed(1m, new DateTimeOffset(2026, 6, 9, 11, 0, 0, TimeSpan.Zero));

        var morph = await AddOrderAsync(patient.Id, encounter.Id, pharmacist.Id, "Morphine 10 mg", morphine.Id, new DateTimeOffset(2026, 6, 10, 7, 0, 0, TimeSpan.Zero));
        _fixture.DbContext.PrescriberClarifications.Add(PrescriberClarification.Create(
            morph.Id, 1, VerificationIssueType.DoseOutOfRange, "Dose seems high?", pharmacist.Id, new DateTimeOffset(2026, 6, 10, 7, 30, 0, TimeSpan.Zero), null));
        morph.MarkAwaitingClarification(new DateTimeOffset(2026, 6, 10, 7, 30, 0, TimeSpan.Zero));

        _fixture.DbContext.ClinicalPharmacyInterventions.Add(ClinicalPharmacyIntervention.Create(
            patient.Id, InterventionType.DoseAdjustment, VerificationIssueSeverity.Significant, "Reduce the dose.", pharmacist.Id,
            new DateTimeOffset(2026, 6, 10, 7, 45, 0, TimeSpan.Zero), encounter.Id, morph.Id));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(patient.Id, amox.Id, morph.Id);
    }

    private async Task<PharmacyOrder> AddOrderAsync(Guid patientId, Guid encounterId, Guid prescriberId, string display, Guid conceptId, DateTimeOffset receivedAt, decimal? requested = null)
    {
        var medicationOrder = MedicationOrder.Create(
            patientId, encounterId, display, "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), prescriberId, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patientId, encounterId, display, MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), receivedAt, conceptId, requestedQuantity: requested);
        _fixture.DbContext.PharmacyOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();
        return order;
    }

    public void Dispose() => _fixture.Dispose();
}
