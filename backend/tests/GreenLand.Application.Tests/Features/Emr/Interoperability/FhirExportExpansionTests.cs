using GreenLand.Application.Features.Emr.Patients.DTOs;
using GreenLand.Application.Common.Constants;
using System.Reflection;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Interoperability;
using GreenLand.Application.Features.Emr.Interoperability.FhirR4;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetEncounterFhir;
using GreenLand.Application.Features.Emr.Interoperability.Queries.GetPatientFhir;
using MediatR;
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

        var result = await new GetVitalsObservationFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService())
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

        var result = await new GetLabObservationFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService())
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

        var result = await new GetImmunizationFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService())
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

        var handler = new GetMedicationAdministrationFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService());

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

        var result = await new GetPathologyDiagnosticReportFhirQueryHandler(_fixture.DbContext, new FakeAuditService(), new FakeCurrentUserService())
            .Handle(new GetPathologyDiagnosticReportFhirQuery(report.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("DiagnosticReport", result.Value.ResourceType);
        Assert.Equal("preliminary", result.Value.Status);
        Assert.Equal("PAT", result.Value.Category[0].Coding![0].Code);
    }

    // ---- The audit trail (HIS-178) -----------------------------------------------------------------

    [Fact]
    public void EveryFhirQueryHandler_TakesTheAuditService_SoNoneOfThemCanExportSilently()
    {
        // THE 14-of-14 assertion, and the reason it is written by reflection rather than as fourteen
        // behavioural tests: HIS-152 audited five handlers and missed nine, and the way it missed them was
        // that nine lived in one file while five had a folder each. A count taken from the shape of the
        // source tree answered a question about the code. This asks the code.
        var handlers = typeof(GetVitalsObservationFhirQueryHandler).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => type.Name.EndsWith("FhirQueryHandler", StringComparison.Ordinal)
                           || type.Name == "GetPatientSummaryBundleQueryHandler")
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToList();

        // Five from HIS-152 plus the eight single-resource handlers and the bundle added here.
        Assert.Equal(14, handlers.Count);

        var silent = handlers
            .Where(type => !type.GetConstructors()
                .Any(constructor => constructor.GetParameters()
                    .Any(parameter => parameter.ParameterType == typeof(IAuditService))))
            .Select(type => type.Name)
            .ToList();

        Assert.True(
            silent.Count == 0,
            "These FHIR handlers can export a patient's data without writing an audit row: " + string.Join(", ", silent));

        // EXTENDED BY HIS-187, and this is what makes the same guard assert the GATE as well as the audit.
        // Every one of those handlers records its export through FhirChartAccessAudit. HIS-187 fused the
        // confidentiality check into that call, so there is no door that writes the access row and skips the
        // check -- provided no second, non-gating door is ever added. That is the assertion below: any method
        // on FhirChartAccessAudit whose name ends "RecordAsync" must hand back an Error to fail with.
        //
        // Written this way rather than as twelve behavioural gate tests because the twelve call sites now
        // share one implementation; what each handler can still get wrong is failing to call it at all, which
        // is what the IAuditService assertion above catches.
        var recordingDoors = typeof(GetVitalsObservationFhirQueryHandler).Assembly
            .GetType("GreenLand.Application.Features.Emr.Interoperability.FhirChartAccessAudit")!
            .GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(method => method.Name.EndsWith("RecordAsync", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(recordingDoors);

        var ungated = recordingDoors
            .Where(method => method.ReturnType != typeof(Task<Error>))
            .Select(method => method.Name)
            .ToList();

        Assert.True(
            ungated.Count == 0,
            "These FhirChartAccessAudit methods record a chart access without returning an Error for the "
            + "caller to refuse with, so a handler could audit an export it never gated: "
            + string.Join(", ", ungated));
    }

    [Fact]
    public async Task AVitalsExport_WritesTheSameChartAccessEventTheInternalReadWould()
    {
        // One handler end to end, as evidence the reflection guard above is guarding something real: a
        // constructor parameter proves the dependency exists, not that it is used.
        var audit = new FakeAuditService();

        var vitals = VitalSigns.Create(
            _patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow, temperatureCelsius: 37.2m);
        _fixture.DbContext.VitalSigns.Add(vitals);
        await _fixture.DbContext.SaveChangesAsync();

        await new GetVitalsObservationFhirQueryHandler(_fixture.DbContext, audit, new FakeCurrentUserService())
            .Handle(new GetVitalsObservationFhirQuery(vitals.Id), CancellationToken.None);

        var recorded = Assert.Single(audit.Events);

        Assert.Equal(_patient.Id, recorded.PatientId);
        Assert.Contains("\"door\":\"fhir\"", recorded.Metadata);
        Assert.Contains("Observation", recorded.Metadata);
    }

    [Fact]
    public async Task AVitalsExport_IsRefusedForAConfidentialPatient_AndTheRefusalIsAudited()
    {
        // The five original FHIR doors are gated door-by-door in FhirChartAccessAuditTests. This is the
        // other family -- the eight handlers HIS-178 added, which share this file -- so the gate is shown
        // working on a handler from each rather than on one and by construction on the other twelve.
        // Re-read rather than reclassifying the constructor's own instance: that one was detached by
        // ChangeTracker.Clear(), so SaveChanges on it persists nothing and the gate -- which reads the
        // level back out of the database -- would see Normal. The first run of this test failed exactly
        // there, which is the useful kind of failure: it proved the gate reads the stored value.
        var tracked = _fixture.DbContext.Patients.Single(x => x.Id == _patient.Id);
        tracked.ClassifyConfidentiality(PatientConfidentialityLevel.Restricted);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var vitals = VitalSigns.Create(
            _patient.Id, _encounter.Id, _user.Id, DateTimeOffset.UtcNow, temperatureCelsius: 37.2m);
        _fixture.DbContext.VitalSigns.Add(vitals);
        await _fixture.DbContext.SaveChangesAsync();

        var audit = new FakeAuditService();

        // Spelled out rather than the file's default caller: FakeCurrentUserService.HasPermission answers
        // true when GrantedPermissions is null, so the default holds every permission there is and a
        // refusal test built on it would pass for the wrong reason (HIS-177 caught exactly that).
        var withoutTier = new FakeCurrentUserService
        {
            UserId = Guid.NewGuid(),
            GrantedPermissions = ["emr:observations:read"],
        };

        var refused = await new GetVitalsObservationFhirQueryHandler(_fixture.DbContext, audit, withoutTier)
            .Handle(new GetVitalsObservationFhirQuery(vitals.Id), CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("Patient.RestrictedAccessDenied", refused.FirstError.Code);

        var denial = Assert.Single(audit.Events);
        Assert.Equal(AuditResults.Failure, denial.Result);
        Assert.Contains("\"resourceType\":\"Observation\"", denial.Metadata);

        // And the caller who holds the tier still gets it, because a gate that refused everybody would
        // have passed the assertion above.
        var withTier = new FakeCurrentUserService
        {
            UserId = Guid.NewGuid(),
            GrantedPermissions = ["emr:observations:read", PatientDto.RestrictedPermissionCode],
        };

        audit.Events.Clear();

        var served = await new GetVitalsObservationFhirQueryHandler(_fixture.DbContext, audit, withTier)
            .Handle(new GetVitalsObservationFhirQuery(vitals.Id), CancellationToken.None);

        Assert.True(served.IsSuccess, served.IsFailure ? served.FirstError.Message : null);
        Assert.Equal(AuditResults.Success, Assert.Single(audit.Events).Result);
    }

    [Fact]
    public async Task AMissingResource_WritesNothing_BecauseAProbeIsNotAChartAccess()
    {
        // Matches the five originals and GetPatientByIdQueryHandler. Recording a probe for an id that is
        // not there would make the trail noisier in exactly the place an investigation needs it quiet --
        // and on the multiplexed Observation route, where a vitals miss is followed by a lab attempt, it
        // would write a row for every lab read.
        var audit = new FakeAuditService();

        await new GetVitalsObservationFhirQueryHandler(_fixture.DbContext, audit, new FakeCurrentUserService())
            .Handle(new GetVitalsObservationFhirQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Empty(audit.Events);
    }

    [Fact]
    public async Task TheWholeChartExport_IsRecordedAsAWholeChartExport_NotAsOneMoreResource()
    {
        // The urgent one. "Somebody exported this patient's entire chart" and "somebody read one lab
        // result" are not the same event, and an investigator reading a scatter of per-resource rows
        // cannot tell which happened. This row is the one that answers it.
        var audit = new FakeAuditService();

        var result = await new GetPatientSummaryBundleQueryHandler(
                _fixture.DbContext, new BundleDelegateSender(_patient.Id), audit, new FakeCurrentUserService())
            .Handle(new GetPatientSummaryBundleQuery(_patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var recorded = Assert.Single(audit.Events);

        Assert.Contains("\"scope\":\"whole-chart\"", recorded.Metadata);
        Assert.Contains("\"resourceType\":\"Bundle\"", recorded.Metadata);

        // The count is the number of resources that actually left, which is why the row is written after
        // the bundle is built rather than when the request arrives.
        Assert.Contains($"\"entryCount\":{result.Value.Total}", recorded.Metadata);
    }

    /// <summary>
    /// An <see cref="ISender"/> answering the two queries this fixture's patient actually reaches: the
    /// patient itself, and the one seeded encounter. The bundle's delegation to the single-resource queries
    /// is their own tests' business; this test is about the bundle's own row.
    ///
    /// <para>
    /// It throws on anything else deliberately, and that is what told me the fixture seeds an encounter — a
    /// double that quietly returned an empty success would have made the entry count wrong and left the
    /// test green while asserting the wrong number.
    /// </para>
    /// </summary>
    private sealed class BundleDelegateSender(Guid patientId) : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            switch (request)
            {
                case GetPatientFhirQuery:
                {
                    var patient = new FhirPatient(
                        "Patient", patientId.ToString(), [], true, [], "female", "1990-01-01", [], []);

                    return Task.FromResult((TResponse)(object)Result.Success(patient));
                }

                case GetEncounterFhirQuery encounter:
                {
                    var resource = new FhirEncounter(
                        "Encounter",
                        encounter.Id.ToString(),
                        "finished",
                        new FhirCoding("http://terminology.hl7.org/CodeSystem/v3-ActCode", "AMB", "ambulatory"),
                        new FhirReference($"Patient/{patientId}"),
                        new FhirPeriod("2026-01-01T00:00:00Z", null),
                        [],
                        ServiceProvider: null);

                    return Task.FromResult((TResponse)(object)Result.Success(resource));
                }

                default:
                    throw new NotSupportedException(
                        $"This double answers the patient and encounter queries only, not {request.GetType().Name}.");
            }
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest =>
            throw new NotSupportedException();

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    public void Dispose() => _fixture.Dispose();
}
