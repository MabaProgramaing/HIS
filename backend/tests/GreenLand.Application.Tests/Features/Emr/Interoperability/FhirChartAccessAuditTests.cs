using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetAllergyIntoleranceFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetConditionFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetEncounterFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetMedicationRequestFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetPatientFhir;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using MediatR;

namespace GreenLand.Application.Tests.Features.Emr.Interoperability;

/// <summary>
/// Reading a chart through the FHIR door writes the same audit event as reading it through the
/// internal API — including the sensitive variant (HIS-152).
///
/// <para>
/// <b>What was wrong.</b> <c>GetPatientByIdQueryHandler</c> wrote
/// <c>emr.patient.chart_viewed</c>, or <c>emr.patient.sensitive_chart_accessed</c> for a patient
/// classified <c>Sensitive</c> or <c>Restricted</c>. All five FHIR resource handlers wrote
/// <b>nothing</b>. An integration engine could pull a colleague's medication history and the trail
/// would not show that anyone had looked — the same chart, two doors, one of them unwatched.
/// </para>
///
/// <para>
/// <b>Every resource is tested, not just the Patient one.</b> Four of the five serve clinical detail
/// about a patient without being "the patient resource", which is exactly the reasoning that left them
/// out in the first place. A medication list is a chart read whatever the resource is called.
/// </para>
/// </summary>
public class FhirChartAccessAuditTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeAuditService _audit = new();
    private readonly Guid _actor = Guid.NewGuid();

    private FakeCurrentUserService Caller() => new() { UserId = _actor };

    /// <summary>
    /// Every door, as (name, a call that opens it). Written as a table so a sixth FHIR resource added
    /// later shows up here as one line rather than as a forgotten handler.
    /// </summary>
    private IEnumerable<(string Resource, Func<Ids, Task<Unit>> Read)> Doors() =>
    [
        ("Patient", async ids =>
        {
            await new GetPatientFhirQueryHandler(_fixture.DbContext, _audit, Caller())
                .Handle(new GetPatientFhirQuery(ids.PatientId), CancellationToken.None);
            return Unit.Value;
        }),
        ("Encounter", async ids =>
        {
            await new GetEncounterFhirQueryHandler(_fixture.DbContext, _audit, Caller())
                .Handle(new GetEncounterFhirQuery(ids.EncounterId), CancellationToken.None);
            return Unit.Value;
        }),
        ("Condition", async ids =>
        {
            await new GetConditionFhirQueryHandler(_fixture.DbContext, _audit, Caller())
                .Handle(new GetConditionFhirQuery(ids.DiagnosisId), CancellationToken.None);
            return Unit.Value;
        }),
        ("AllergyIntolerance", async ids =>
        {
            await new GetAllergyIntoleranceFhirQueryHandler(_fixture.DbContext, _audit, Caller())
                .Handle(new GetAllergyIntoleranceFhirQuery(ids.AllergyId), CancellationToken.None);
            return Unit.Value;
        }),
        ("MedicationRequest", async ids =>
        {
            await new GetMedicationRequestFhirQueryHandler(_fixture.DbContext, _audit, Caller())
                .Handle(new GetMedicationRequestFhirQuery(ids.MedicationOrderId), CancellationToken.None);
            return Unit.Value;
        }),
    ];

    [Fact]
    public async Task EveryFhirResource_AuditsTheReadWithActorAndPatient()
    {
        var ids = await SeedAsync(PatientConfidentialityLevel.Normal);

        foreach (var (resource, read) in Doors())
        {
            _audit.Events.Clear();

            await read(ids);

            var recorded = Assert.Single(_audit.Events);
            Assert.Equal(ClinicalAuditEventTypes.PatientChartViewed, recorded.EventType);
            Assert.Equal(AuditResults.Success, recorded.Result);
            Assert.Equal(_actor, recorded.ActorUserId);
            Assert.Equal(ids.PatientId, recorded.PatientId);

            // The trail can tell the two doors apart, which is the question this task makes askable:
            // "the same chart, read twice — was one of those an export?"
            Assert.Contains("\"door\":\"fhir\"", recorded.Metadata);
            Assert.Contains($"\"resourceType\":\"{resource}\"", recorded.Metadata);
        }
    }

    [Fact]
    public async Task EveryFhirResource_RaisesTheSensitiveVariant_ForAFlaggedPatient()
    {
        // The half a per-handler copy would have got wrong. A missing row is a gap; a SENSITIVE access
        // recorded as an ordinary one is worse, because the trail then looks complete.
        var ids = await SeedAsync(PatientConfidentialityLevel.Restricted);

        foreach (var (resource, read) in Doors())
        {
            _audit.Events.Clear();

            await read(ids);

            var recorded = Assert.Single(_audit.Events);
            Assert.Equal(ClinicalAuditEventTypes.SensitivePatientChartAccessed, recorded.EventType);
            Assert.Equal(ids.PatientId, recorded.PatientId);
        }
    }

    [Fact]
    public async Task ASensitivePatient_IsDetectedFromTheirOwnRecord_NotFromTheResourceBeingRead()
    {
        // Sensitive is worth its own case alongside Restricted: it is the level that, before HIS-149,
        // changed an audit event name and nothing else, so it is the one most likely to be treated as
        // "not really flagged".
        var ids = await SeedAsync(PatientConfidentialityLevel.Sensitive);

        await new GetMedicationRequestFhirQueryHandler(_fixture.DbContext, _audit, Caller())
            .Handle(new GetMedicationRequestFhirQuery(ids.MedicationOrderId), CancellationToken.None);

        var recorded = Assert.Single(_audit.Events);
        Assert.Equal(ClinicalAuditEventTypes.SensitivePatientChartAccessed, recorded.EventType);
    }

    [Fact]
    public async Task AResourceThatDoesNotExist_WritesNoAuditEvent()
    {
        // Matches GetPatientByIdQueryHandler, which has its own test for this. A probe for an id that
        // is not there is not a chart access, and recording one would make the trail noisier in
        // exactly the place an investigation needs it quiet.
        await SeedAsync(PatientConfidentialityLevel.Normal);

        await new GetPatientFhirQueryHandler(_fixture.DbContext, _audit, Caller())
            .Handle(new GetPatientFhirQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Empty(_audit.Events);
    }

    [Fact]
    public async Task TheReadStillReturnsTheResource_BecauseThisTaskAuditsRatherThanGates()
    {
        // Out of scope says "changing what FHIR returns". So a confidential patient is RECORDED here,
        // not refused — even though HIS-149 now refuses the same patient through the internal API.
        // That asymmetry is real and is reported in this task's LOG rather than fixed here.
        var ids = await SeedAsync(PatientConfidentialityLevel.Restricted);

        var result = await new GetPatientFhirQueryHandler(_fixture.DbContext, _audit, Caller())
            .Handle(new GetPatientFhirQuery(ids.PatientId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ids.PatientId.ToString(), result.Value.Id);
    }

    // ---- Harness -----------------------------------------------------------------------------------

    private sealed record Ids(Guid PatientId, Guid EncounterId, Guid DiagnosisId, Guid AllergyId, Guid MedicationOrderId);

    private async Task<Ids> SeedAsync(PatientConfidentialityLevel level)
    {
        var db = _fixture.DbContext;

        var patient = Patient.Create(
            PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female,
            confidentialityLevel: level);
        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Review", "Main", DateTimeOffset.UtcNow);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        var recorder = AppUser.Create(
            "dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        db.AppUsers.Add(recorder);
        await db.SaveChangesAsync();

        var code = ClinicalCode.Create("http://hl7.org/fhir/sid/icd-10", "J45.909", "Asthma, unspecified");
        var diagnosis = Diagnosis.Create(
            patient.Id, encounter.Id, code, "Asthma", DiagnosisType.Confirmed, DateTimeOffset.UtcNow);
        db.Diagnoses.Add(diagnosis);

        var allergy = Allergy.Create(
            patient.Id, AllergyCategory.Medication, "Penicillin", "Hives", AllergySeverity.Severe,
            AllergyCriticality.High, AllergyVerificationStatus.Confirmed, recorder.Id, DateTimeOffset.UtcNow);
        db.Allergies.Add(allergy);

        var order = MedicationOrder.Create(
            patient.Id, encounter.Id, "Salbutamol 100 mcg", "2 puffs", MedicationRoute.Inhalation, "PRN",
            new DateOnly(2026, 6, 1), recorder.Id, MedicationSource.Outpatient);
        db.MedicationOrders.Add(order);

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new Ids(patient.Id, encounter.Id, diagnosis.Id, allergy.Id, order.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
