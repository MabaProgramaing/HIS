using GreenLand.Application.Features.Emr.Interoperability;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Interoperability;

public class FhirExportExpansionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Patient _patient;
    private readonly AppUser _user;
    private readonly Encounter _encounter;

    public FhirExportExpansionTests()
    {
        _patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _user = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Khalil"), ContactInfo.Create("omar@example.com"));
        _encounter = Encounter.Create(_patient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow);

        _fixture.DbContext.Patients.Add(_patient);
        _fixture.DbContext.AppUsers.Add(_user);
        _fixture.DbContext.Encounters.Add(_encounter);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task VitalSigns_ExportAsVitalSignsPanel_WithLoincComponents()
    {
        var vitals = VitalSigns.Create(
            _patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow,
            temperatureCelsius: 37.2m, systolicBloodPressure: 120, diastolicBloodPressure: 80, heartRate: 72);
        _fixture.DbContext.VitalSigns.Add(vitals);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new GetVitalsObservationFhirQueryHandler(_fixture.DbContext)
            .Handle(new GetVitalsObservationFhirQuery(vitals.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Observation", result.Value.ResourceType);
        Assert.Equal("vital-signs", result.Value.Category[0].Coding![0].Code);
        Assert.Equal("85353-1", result.Value.Code.Coding![0].Code);
        Assert.Equal(4, result.Value.Component!.Count);
        Assert.Contains(result.Value.Component, c => c.Code.Coding![0].Code == "8480-6" && c.ValueQuantity!.Value == 120);
    }

    [Fact]
    public async Task LaboratoryResult_ExportsValueUnitAndCriticalInterpretation()
    {
        var order = ClinicalOrder.Create(
            _patient.Id, _encounter.Id, OrderType.Laboratory, OrderPriority.Routine, _user.Id, "K+", DateTimeOffset.UtcNow);
        _fixture.DbContext.ClinicalOrders.Add(order);

        var lab = LaboratoryResult.Create(
            _patient.Id, order.Id, LaboratoryDomain.Chemistry, "Potassium",
            resultedAt: DateTimeOffset.UtcNow, numericResult: 6.8m, unit: "mmol/L",
            referenceRange: "3.5-5.1", abnormalFlag: true, criticalFlag: true);
        _fixture.DbContext.LaboratoryResults.Add(lab);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new GetLabObservationFhirQueryHandler(_fixture.DbContext)
            .Handle(new GetLabObservationFhirQuery(lab.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("laboratory", result.Value.Category[0].Coding![0].Code);
        Assert.Equal("Potassium", result.Value.Code.Text);
        Assert.Equal(6.8m, result.Value.ValueQuantity!.Value);
        Assert.Equal("mmol/L", result.Value.ValueQuantity.Unit);
        Assert.Equal("Critical", result.Value.Interpretation![0].Text);
        Assert.Equal("3.5-5.1", result.Value.ReferenceRange![0].Text);
    }

    [Fact]
    public async Task Immunization_ExportsVaccineLotAndDoseNumber()
    {
        var immunization = Immunization.Create(
            _patient.Id, "Hepatitis B vaccine", _user.Id, DateTimeOffset.UtcNow,
            doseNumber: 2, batchNumber: "HB-778");
        _fixture.DbContext.Immunizations.Add(immunization);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new GetImmunizationFhirQueryHandler(_fixture.DbContext)
            .Handle(new GetImmunizationFhirQuery(immunization.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("completed", result.Value.Status);
        Assert.Equal("Hepatitis B vaccine", result.Value.VaccineCode.Text);
        Assert.Equal("HB-778", result.Value.LotNumber);
        Assert.Equal(2, result.Value.ProtocolApplied![0].DoseNumberPositiveInt);
    }

    [Fact]
    public async Task GivenDose_ExportsAsCompletedAdministration_ScheduledDoseRefuses()
    {
        var order = MedicationOrder.Create(
            _patient.Id, _encounter.Id, "Ceftriaxone", "1", MedicationRoute.IV, "OD",
            DateOnly.FromDateTime(DateTime.UtcNow), _user.Id, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(order);

        var given = MedicationAdministration.Create(_patient.Id, order.Id, "Ceftriaxone", DateTimeOffset.UtcNow, "1 g", "IV");
        given.RecordGiven(_user.Id, DateTimeOffset.UtcNow, null);
        var scheduled = MedicationAdministration.Create(_patient.Id, order.Id, "Ceftriaxone", DateTimeOffset.UtcNow.AddHours(12));
        _fixture.DbContext.MedicationAdministrations.AddRange(given, scheduled);
        await _fixture.DbContext.SaveChangesAsync();

        var handler = new GetMedicationAdministrationFhirQueryHandler(_fixture.DbContext);

        var givenResult = await handler.Handle(new GetMedicationAdministrationFhirQuery(given.Id), CancellationToken.None);
        Assert.True(givenResult.IsSuccess);
        Assert.Equal("completed", givenResult.Value.Status);
        Assert.Equal("Ceftriaxone", givenResult.Value.MedicationCodeableConcept.Text);

        var scheduledResult = await handler.Handle(new GetMedicationAdministrationFhirQuery(scheduled.Id), CancellationToken.None);
        Assert.True(scheduledResult.IsFailure);
        Assert.Equal("Fhir.NotAnEvent", scheduledResult.FirstError.Code);
    }

    [Fact]
    public async Task PathologyReport_ExportsAsPathologyDiagnosticReport()
    {
        var report = PathologyReport.Create(_patient.Id, "Skin biopsy, left forearm", collectedAt: DateTimeOffset.UtcNow);
        _fixture.DbContext.PathologyReports.Add(report);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new GetPathologyDiagnosticReportFhirQueryHandler(_fixture.DbContext)
            .Handle(new GetPathologyDiagnosticReportFhirQuery(report.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("DiagnosticReport", result.Value.ResourceType);
        Assert.Equal("preliminary", result.Value.Status);
        Assert.Equal("PAT", result.Value.Category[0].Coding![0].Code);
    }

    public void Dispose() => _fixture.Dispose();
}
