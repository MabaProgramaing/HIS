using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Features.Emr.Patients.Queries.GetPatientChartContext;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class GetPatientChartContextQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Patient _patient;

    public GetPatientChartContextQueryHandlerTests()
    {
        _patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(_patient);

        var provider = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);

        var closedEncounter = Encounter.Create(
            _patient.Id, EncounterType.Outpatient, "Follow-up", "Main Hospital", DateTimeOffset.UtcNow.AddDays(-30));
        closedEncounter.Complete(DateTimeOffset.UtcNow.AddDays(-30).AddHours(1));
        var openEncounter = Encounter.Create(
            _patient.Id, EncounterType.Inpatient, "Chest pain", "Main Hospital", DateTimeOffset.UtcNow.AddDays(-2),
            department: "Cardiology", providerId: provider.Id);
        _fixture.DbContext.Encounters.AddRange(closedEncounter, openEncounter);

        var ward = Ward.Create("W1", "Medical Ward");
        var room = Room.Create(ward.Id, "R12");
        var bed = Bed.Create(room.Id, "B3");
        _fixture.DbContext.Wards.Add(ward);
        _fixture.DbContext.Rooms.Add(room);
        _fixture.DbContext.Beds.Add(bed);

        var dischargedAdmission = Admission.Create(
            _patient.Id, AdmissionType.Elective, AdmissionSource.OutpatientClinic, provider.Id, ward.Id, room.Id, bed.Id,
            DateTimeOffset.UtcNow.AddDays(-30));
        dischargedAdmission.Discharge(DateTimeOffset.UtcNow.AddDays(-28), EncounterDispositionType.Home);
        var activeAdmission = Admission.Create(
            _patient.Id, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, provider.Id, ward.Id, room.Id, bed.Id,
            DateTimeOffset.UtcNow.AddDays(-2), admittingDiagnosisText: "Unstable angina");
        _fixture.DbContext.Admissions.AddRange(dischargedAdmission, activeAdmission);

        var activeAllergy = Allergy.Create(
            _patient.Id, AllergyCategory.Medication, "Penicillin", "Anaphylaxis", AllergySeverity.LifeThreatening,
            AllergyCriticality.High, AllergyVerificationStatus.Confirmed, provider.Id, DateTimeOffset.UtcNow);
        var resolvedAllergy = Allergy.Create(
            _patient.Id, AllergyCategory.Food, "Peanut", "Rash", AllergySeverity.Mild,
            AllergyCriticality.Low, AllergyVerificationStatus.Confirmed, provider.Id, DateTimeOffset.UtcNow);
        resolvedAllergy.ChangeStatus(AllergyStatus.Resolved);
        _fixture.DbContext.Allergies.AddRange(activeAllergy, resolvedAllergy);

        var criticalAlert = ClinicalAlert.Create(
            _patient.Id, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical, "Penicillin allergy on file.",
            "AllergyRule", 1);
        var infoAlert = ClinicalAlert.Create(
            _patient.Id, ClinicalAlertType.DuplicateOrder, ClinicalAlertSeverity.Info, "Duplicate order.", "DuplicateRule", 1);
        var acknowledgedAlert = ClinicalAlert.Create(
            _patient.Id, ClinicalAlertType.DuplicateOrder, ClinicalAlertSeverity.Warning, "Duplicate order.", "DuplicateRule", 1);
        acknowledgedAlert.Acknowledge(provider.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalAlerts.AddRange(criticalAlert, infoAlert, acknowledgedAlert);

        var order = ClinicalOrder.Create(
            _patient.Id, openEncounter.Id, OrderType.Laboratory, OrderPriority.Routine, provider.Id, "CBC", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);
        _fixture.DbContext.LaboratoryResults.Add(
            LaboratoryResult.Create(_patient.Id, order.Id, LaboratoryDomain.Hematology, "Potassium", criticalFlag: true));
        _fixture.DbContext.LaboratoryResults.Add(
            LaboratoryResult.Create(_patient.Id, order.Id, LaboratoryDomain.Hematology, "WBC"));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ReturnsTheOpenEncounterAndActiveAdmissionOnly()
    {
        var handler = new GetPatientChartContextQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetPatientChartContextQuery(_patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.CurrentEncounter);
        Assert.Equal("Chest pain", result.Value.CurrentEncounter!.Reason);
        Assert.Equal("Rana Nasser", result.Value.CurrentEncounter.ProviderName);
        Assert.NotNull(result.Value.CurrentAdmission);
        Assert.Equal("Medical Ward", result.Value.CurrentAdmission!.WardName);
        Assert.Equal("R12", result.Value.CurrentAdmission.RoomCode);
        Assert.Equal("B3", result.Value.CurrentAdmission.BedCode);
        Assert.Equal("Unstable angina", result.Value.CurrentAdmission.AdmittingDiagnosis);
        Assert.Equal("Rana Nasser", result.Value.CurrentAdmission.ResponsibleProviderName);
    }

    [Fact]
    public async Task Handle_ReturnsActiveAllergiesAndOutstandingSafetyCounts()
    {
        var handler = new GetPatientChartContextQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetPatientChartContextQuery(_patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var allergy = Assert.Single(result.Value.ActiveAllergies);
        Assert.Equal("Penicillin", allergy.Allergen);
        Assert.Equal(2, result.Value.ActiveAlertCount);
        Assert.Equal(1, result.Value.CriticalAlertCount);
        Assert.Equal(1, result.Value.UnacknowledgedCriticalResultCount);
    }

    [Fact]
    public async Task Handle_SurfacesIsolationAndAcuityFromTheLatestTriage()
    {
        var provider = _fixture.DbContext.AppUsers.First();
        var encounter = _fixture.DbContext.Encounters.First(e => e.Reason == "Chest pain");

        var older = TriageAssessment.Create(
            _patient.Id, encounter.Id, 4, "Cough", provider.Id, DateTimeOffset.UtcNow.AddDays(-2));
        var latest = TriageAssessment.Create(
            _patient.Id, encounter.Id, 2, "Chest pain", provider.Id, DateTimeOffset.UtcNow,
            isolationRequired: true, isolationReason: "Suspected TB");
        _fixture.DbContext.TriageAssessments.AddRange(older, latest);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPatientChartContextQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetPatientChartContextQuery(_patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsolationRequired);
        Assert.Equal("Suspected TB", result.Value.IsolationReason);
        Assert.Equal(2, result.Value.LatestTriageAcuity);
    }

    [Fact]
    public async Task Handle_ReturnsNotFoundForAnUnknownPatient()
    {
        var handler = new GetPatientChartContextQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetPatientChartContextQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    [Fact]
    public void Query_RequiresPatientReadPermission()
    {
        // The banner query returns the open encounter, the bed the patient is in, active allergies
        // and the safety counts, but carried no IRequirePermission -- so AuthorizationBehavior waved
        // every signed-in user (storekeeper, HR clerk) through to any patient's chart by id.
        var query = new GetPatientChartContextQuery(Guid.NewGuid());

        Assert.Equal("emr:patients:read", ((IRequirePermission)query).PermissionCode);
    }

    public void Dispose() => _fixture.Dispose();
}
