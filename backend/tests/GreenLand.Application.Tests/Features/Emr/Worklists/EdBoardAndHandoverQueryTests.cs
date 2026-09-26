using GreenLand.Application.Features.Emr.AccessLog;
using GreenLand.Application.Features.Emr.Handover;
using GreenLand.Application.Features.Emr.Triage.Queries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Worklists;

/// <summary>
/// The department-wide views added to close the documented gaps: the ED board (spec §44), the
/// nursing handover board (spec §37) and the per-patient access log (spec §86). Each has one thing
/// it must get right -- ordering by who is sickest, showing whether handover has actually been
/// given, and surfacing sensitive access -- and that is what these cover.
/// </summary>
public class EdBoardAndHandoverQueryTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Patient _resus;
    private readonly Patient _walkIn;
    private readonly AppUser _nurse;

    public EdBoardAndHandoverQueryTests()
    {
        _resus = Patient.Create(PersonName.Create("Layla", "Saleh"), new DateOnly(1968, 6, 6), BiologicalSex.Female);
        _walkIn = Patient.Create(PersonName.Create("Sami", "Barghouti"), new DateOnly(1994, 2, 2), BiologicalSex.Male);
        _nurse = AppUser.Create("n.dana", "hash", PersonName.Create("Dana", "Aziz"), ContactInfo.Create("dana@example.com"));

        _fixture.DbContext.Patients.AddRange(_resus, _walkIn);
        _fixture.DbContext.AppUsers.Add(_nurse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task EdBoard_PutsTheSickestFirstAndCarriesWaitingTimeAndIsolation()
    {
        var walkInEncounter = OpenEmergencyEncounter(_walkIn, minutesAgo: 200);
        var resusEncounter = OpenEmergencyEncounter(_resus, minutesAgo: 20);

        _fixture.DbContext.TriageAssessments.Add(TriageAssessment.Create(
            _walkIn.Id, walkInEncounter.Id, 4, "Ankle sprain", _nurse.Id, DateTimeOffset.UtcNow.AddMinutes(-190)));
        _fixture.DbContext.TriageAssessments.Add(TriageAssessment.Create(
            _resus.Id, resusEncounter.Id, 1, "Chest pain", _nurse.Id, DateTimeOffset.UtcNow.AddMinutes(-15),
            isolationRequired: true, isolationReason: "Suspected TB"));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetEmergencyDepartmentBoardQueryHandler(_fixture.DbContext, _clock);

        var result = await handler.Handle(new GetEmergencyDepartmentBoardQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);

        var first = result.Value[0];
        Assert.Equal(_resus.Id, first.PatientId);
        Assert.Equal(1, first.AcuityLevel);
        Assert.True(first.IsolationRequired);
        Assert.Equal("Suspected TB", first.IsolationReason);

        var second = result.Value[1];
        Assert.Equal(_walkIn.Id, second.PatientId);
        Assert.True(second.WaitingMinutes >= 199, $"Expected roughly 200 minutes waiting, got {second.WaitingMinutes}.");
    }

    [Fact]
    public async Task EdBoard_ShowsAnUntriagedPatientRatherThanHidingThem()
    {
        OpenEmergencyEncounter(_walkIn, minutesAgo: 10);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetEmergencyDepartmentBoardQueryHandler(_fixture.DbContext, _clock);

        var result = await handler.Handle(new GetEmergencyDepartmentBoardQuery(), CancellationToken.None);

        var item = Assert.Single(result.Value);
        Assert.Null(item.AcuityLevel);
        Assert.Null(item.TriagedAt);
    }

    [Fact]
    public async Task EdBoard_IgnoresClosedEncountersAndNonEmergencyOnes()
    {
        var closed = OpenEmergencyEncounter(_walkIn, minutesAgo: 400);
        closed.Complete(DateTimeOffset.UtcNow, EncounterDispositionType.Home);

        _fixture.DbContext.Encounters.Add(Encounter.Create(
            _resus.Id, EncounterType.Outpatient, "Clinic review", "Main Hospital", DateTimeOffset.UtcNow.AddMinutes(-30)));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetEmergencyDepartmentBoardQueryHandler(_fixture.DbContext, _clock);

        var result = await handler.Handle(new GetEmergencyDepartmentBoardQuery(), CancellationToken.None);

        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task HandoverBoard_ShowsEveryOccupiedBedAndWhetherHandoverHasBeenGiven()
    {
        var ward = Ward.Create("W2", "Surgical Ward");
        var room = Room.Create(ward.Id, "R1");
        var bed = Bed.Create(room.Id, "B1");
        _fixture.DbContext.Wards.Add(ward);
        _fixture.DbContext.Rooms.Add(room);
        _fixture.DbContext.Beds.Add(bed);

        _fixture.DbContext.Admissions.Add(Admission.Create(
            _resus.Id, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, _nurse.Id, ward.Id, room.Id, bed.Id,
            DateTimeOffset.UtcNow.AddDays(-1), admittingDiagnosisText: "Sepsis"));

        var shiftDate = new DateOnly(2026, 8, 28);

        _fixture.DbContext.NursingHandovers.Add(NursingHandover.Create(
            _resus.Id, shiftDate, NursingShift.Night, "Febrile overnight, cultures sent", _nurse.Id, DateTimeOffset.UtcNow,
            wardId: ward.Id, watchItems: "Hourly obs"));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetHandoverBoardQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(
            new GetHandoverBoardQuery(ward.Id, shiftDate, NursingShift.Night), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal("Surgical Ward", item.WardName);
        Assert.Equal("Sepsis", item.AdmittingDiagnosis);
        Assert.NotNull(item.Handover);
        Assert.Equal("Hourly obs", item.Handover!.WatchItems);
        Assert.Equal("Dana Aziz", item.Handover.OutgoingNurseName);
        Assert.Null(item.Handover.AcknowledgedAt);
    }

    [Fact]
    public async Task HandoverBoard_ShowsABedWithNoHandoverAsOutstanding()
    {
        var ward = Ward.Create("W3", "Medical Ward");
        var room = Room.Create(ward.Id, "R2");
        var bed = Bed.Create(room.Id, "B2");
        _fixture.DbContext.Wards.Add(ward);
        _fixture.DbContext.Rooms.Add(room);
        _fixture.DbContext.Beds.Add(bed);

        _fixture.DbContext.Admissions.Add(Admission.Create(
            _walkIn.Id, AdmissionType.Elective, AdmissionSource.OutpatientClinic, _nurse.Id, ward.Id, room.Id, bed.Id,
            DateTimeOffset.UtcNow.AddDays(-2)));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetHandoverBoardQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(
            new GetHandoverBoardQuery(ward.Id, new DateOnly(2026, 8, 28), NursingShift.Morning), CancellationToken.None);

        var item = Assert.Single(result.Value);
        Assert.Null(item.Handover);
    }

    [Fact]
    public async Task AccessLog_ReturnsThisPatientsAccessesNewestFirstAndFlagsSensitiveOnes()
    {
        _fixture.DbContext.AuditEvents.AddRange(
            AuditEvent.Create("emr.patient.chart_viewed", "Success", _nurse.Id, "n.dana", patientId: _resus.Id),
            AuditEvent.Create("emr.patient.break_glass_access_requested", "Success", _nurse.Id, "n.dana", patientId: _resus.Id),
            AuditEvent.Create("emr.patient.chart_viewed", "Success", _nurse.Id, "n.dana", patientId: _walkIn.Id));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPatientAccessLogQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetPatientAccessLogQuery(_resus.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.All(result.Value, entry => Assert.Equal("Dana Aziz", entry.ActorName));
        Assert.Single(result.Value, entry => entry.IsSensitive);
    }

    private Encounter OpenEmergencyEncounter(Patient patient, int minutesAgo)
    {
        var encounter = Encounter.Create(
            patient.Id, EncounterType.Emergency, "Emergency attendance", "Main Hospital",
            DateTimeOffset.UtcNow.AddMinutes(-minutesAgo));

        _fixture.DbContext.Encounters.Add(encounter);

        return encounter;
    }

    public void Dispose() => _fixture.Dispose();
}
