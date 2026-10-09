using GreenLand.Application.Features.Emr.Adt.Commands.AdmitPatient;
using GreenLand.Application.Features.Emr.Adt.Commands.DischargeAdmission;
using GreenLand.Application.Features.Emr.Adt.Commands.TransferAdmission;
using GreenLand.Application.Features.Emr.Consents.Commands;
using GreenLand.Application.Features.Emr.MedicationAdministrations.Commands;
using GreenLand.Application.Features.Emr.Procedures.Commands.RecordProcedure;
using GreenLand.Application.Features.Emr.Triage.Commands.RecordTriage;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.Adt;

/// <summary>
/// Core flows of the P3 domains: ADT bed lifecycle, eMAR outcomes, procedure/triage/consent
/// structured entry (spec §8/§32/§38/§44/§55).
/// </summary>
public class AdtAndClinicalDomainsTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _patientId;
    private readonly Guid _encounterId;
    private readonly Guid _bedId;
    private readonly Guid _secondBedId;

    public AdtAndClinicalDomainsTests()
    {
        ClinicalReferenceSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();

        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        _currentUser.UserId = provider.Id;

        var encounter = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);
        _encounterId = encounter.Id;

        var ward = Ward.Create("MED1", "Medical Ward 1", "قسم الباطنية 1");
        _fixture.DbContext.Wards.Add(ward);
        var room = Room.Create(ward.Id, "101");
        _fixture.DbContext.Rooms.Add(room);
        var bedA = Bed.Create(room.Id, "A");
        var bedB = Bed.Create(room.Id, "B");
        _fixture.DbContext.Beds.AddRange(bedA, bedB);
        _bedId = bedA.Id;
        _secondBedId = bedB.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> AdmitAsync()
    {
        var handler = new AdmitPatientCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        var result = await handler.Handle(
            new AdmitPatientCommand(_patientId, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, _bedId, _encounterId),
            CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task ListAvailableBeds_ReturnsFreeBedsWithLocationPath_AndFiltersByWard()
    {
        var handler = new GreenLand.Application.Features.Emr.Adt.Queries.ListAvailableBedsQueryHandler(_fixture.DbContext);

        var all = await handler.Handle(
            new GreenLand.Application.Features.Emr.Adt.Queries.ListAvailableBedsQuery(), CancellationToken.None);
        Assert.True(all.IsSuccess);
        Assert.Equal(2, all.Value.Count);
        Assert.All(all.Value, b => Assert.Equal("MED1", b.WardCode));

        await AdmitAsync();
        var afterAdmit = await handler.Handle(
            new GreenLand.Application.Features.Emr.Adt.Queries.ListAvailableBedsQuery(), CancellationToken.None);
        Assert.True(afterAdmit.IsSuccess);
        Assert.Equal(_secondBedId, Assert.Single(afterAdmit.Value).BedId);

        var otherWard = await handler.Handle(
            new GreenLand.Application.Features.Emr.Adt.Queries.ListAvailableBedsQuery(Guid.NewGuid()), CancellationToken.None);
        Assert.True(otherWard.IsSuccess);
        Assert.Empty(otherWard.Value);
    }

    [Fact]
    public async Task Admit_OccupiesBed_AndBlocksSecondActiveAdmission()
    {
        await AdmitAsync();

        var bed = await _fixture.DbContext.Beds.FindAsync(_bedId);
        Assert.Equal(BedStatus.Occupied, bed!.Status);

        var handler = new AdmitPatientCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        var second = await handler.Handle(
            new AdmitPatientCommand(_patientId, AdmissionType.Elective, AdmissionSource.Direct, _secondBedId),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("Admission.AlreadyAdmitted", second.FirstError.Code);
    }

    [Fact]
    public async Task Transfer_MovesPatient_ReleasesOldBed_AndWritesHistoryRow()
    {
        var admissionId = await AdmitAsync();

        var handler = new TransferAdmissionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        var result = await handler.Handle(
            new TransferAdmissionCommand(admissionId, ToBedId: _secondBedId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(BedStatus.Available, (await _fixture.DbContext.Beds.FindAsync(_bedId))!.Status);
        Assert.Equal(BedStatus.Occupied, (await _fixture.DbContext.Beds.FindAsync(_secondBedId))!.Status);

        var admission = await _fixture.DbContext.Admissions.FindAsync(admissionId);
        Assert.Equal(_secondBedId, admission!.BedId);

        var transfer = _fixture.DbContext.AdmissionTransfers.Single(t => t.AdmissionId == admissionId);
        Assert.Equal(AdmissionTransferType.Bed, transfer.TransferType);
        Assert.Equal(_bedId, transfer.FromBedId);
        Assert.Equal(_secondBedId, transfer.ToBedId);
    }

    [Fact]
    public async Task Discharge_ReleasesBed_AndClosesAdmission()
    {
        var admissionId = await AdmitAsync();

        var handler = new DischargeAdmissionCommandHandler(_fixture.UnitOfWork, _clock, _fixture.DbContext, _currentUser);
        var result = await handler.Handle(
            new DischargeAdmissionCommand(admissionId, EncounterDispositionType.Home), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var admission = await _fixture.DbContext.Admissions.FindAsync(admissionId);
        Assert.Equal(AdmissionStatus.Discharged, admission!.Status);
        Assert.Equal(BedStatus.Available, (await _fixture.DbContext.Beds.FindAsync(_bedId))!.Status);
    }

    [Fact]
    public async Task Mar_ScheduleAndRecordNotGiven_ResolvesCodedReason()
    {
        var order = MedicationOrder.Create(
            _patientId, _encounterId, "Metformin 500 mg", "500 mg", MedicationRoute.Oral, "BID",
            new DateOnly(2026, 8, 1), _currentUser.UserId!.Value, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(order);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var scheduleHandler = new ScheduleMedicationAdministrationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        var scheduled = await scheduleHandler.Handle(
            new ScheduleMedicationAdministrationCommand(order.Id, DateTimeOffset.UtcNow.AddHours(1)), CancellationToken.None);
        Assert.True(scheduled.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var reasonItem = _fixture.DbContext.ClinicalCatalogItems
            .First(i => _fixture.DbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == "reason-not-administered"));

        var outcomeHandler = new RecordAdministrationNotGivenCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);
        var outcome = await outcomeHandler.Handle(
            new RecordAdministrationNotGivenCommand(scheduled.Value, MedicationAdministrationStatus.Refused, ReasonItemId: reasonItem.Id),
            CancellationToken.None);

        Assert.True(outcome.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var administration = await _fixture.DbContext.MedicationAdministrations.FindAsync(scheduled.Value);
        Assert.Equal(MedicationAdministrationStatus.Refused, administration!.Status);
        Assert.Equal(reasonItem.Id, administration.NotGivenReasonItemId);
        Assert.Equal(reasonItem.NameEn, administration.NotGivenReason);
        Assert.Equal("Metformin 500 mg", administration.MedicationName);
    }

    [Fact]
    public async Task Procedure_WithDefinition_ResolvesNameSnapshot()
    {
        var definition = _fixture.DbContext.ProcedureDefinitions.First();
        var handler = new RecordProcedureCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser);

        var result = await handler.Handle(
            new RecordProcedureCommand(_patientId, null, DateTimeOffset.UtcNow, definition.Id, _encounterId),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var record = await _fixture.DbContext.ProcedureRecords.FindAsync(result.Value);
        Assert.Equal(definition.NameEn, record!.ProcedureName);
        Assert.Equal(definition.Id, record.ProcedureDefinitionId);
    }

    [Fact]
    public async Task Consent_ByGuardianWithoutName_IsRejected()
    {
        var consentType = _fixture.DbContext.ClinicalCatalogItems
            .First(i => _fixture.DbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == "consent-type"));
        var handler = new CaptureConsentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

        var result = await handler.Handle(
            new CaptureConsentCommand(_patientId, null, ConsentGivenBy.Guardian, consentType.Id),
            CancellationToken.None);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Triage_WithSymptomItem_ResolvesComplaintSnapshot()
    {
        var symptom = _fixture.DbContext.ClinicalCatalogItems
            .First(i => _fixture.DbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == "symptom"));
        var handler = new RecordTriageCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

        var result = await handler.Handle(
            new RecordTriageCommand(_patientId, _encounterId, 2, null, symptom.Id, PainScore: 7),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var triage = await _fixture.DbContext.TriageAssessments.FindAsync(result.Value);
        Assert.Equal(symptom.NameEn, triage!.PresentingComplaint);
        Assert.Equal(2, triage.AcuityLevel);
    }

    public void Dispose() => _fixture.Dispose();
}
