using GreenLand.Application.Features.Emr.Adt.Queries.GetInpatientCensus;
using GreenLand.Application.Features.Emr.ClinicalNotes.Queries.GetUnsignedNoteWorklist;
using GreenLand.Application.Features.Emr.MedicationAdministrations.Queries.GetDueMedicationWorklist;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Worklists;

/// <summary>
/// The cross-patient clinical worklists behind the dashboard cards (spec §58): they must carry
/// patient identity, exclude anything already dealt with, and put the longest-waiting item first.
/// </summary>
public class ClinicalWorklistQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Patient _inpatient;
    private readonly Patient _outpatient;
    private readonly AppUser _provider;

    public ClinicalWorklistQueryHandlerTests()
    {
        _inpatient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _outpatient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1975, 3, 3), BiologicalSex.Male);
        _provider = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.Patients.AddRange(_inpatient, _outpatient);
        _fixture.DbContext.AppUsers.Add(_provider);

        var ward = Ward.Create("W1", "Medical Ward");
        var room = Room.Create(ward.Id, "R12");
        var bed = Bed.Create(room.Id, "B3");
        _fixture.DbContext.Wards.Add(ward);
        _fixture.DbContext.Rooms.Add(room);
        _fixture.DbContext.Beds.Add(bed);

        _fixture.DbContext.Admissions.Add(Admission.Create(
            _inpatient.Id, AdmissionType.Emergency, AdmissionSource.EmergencyDepartment, _provider.Id, ward.Id, room.Id, bed.Id,
            DateTimeOffset.UtcNow.AddDays(-3), admittingDiagnosisText: "Pneumonia"));

        var discharged = Admission.Create(
            _outpatient.Id, AdmissionType.Elective, AdmissionSource.OutpatientClinic, _provider.Id, ward.Id, room.Id, bed.Id,
            DateTimeOffset.UtcNow.AddDays(-30));
        discharged.Discharge(DateTimeOffset.UtcNow.AddDays(-29), EncounterDispositionType.Home);
        _fixture.DbContext.Admissions.Add(discharged);

        _fixture.DbContext.ClinicalAlerts.Add(ClinicalAlert.Create(
            _inpatient.Id, ClinicalAlertType.AllergyWarning, ClinicalAlertSeverity.Critical, "Penicillin allergy.", "AllergyRule", 1));
        _fixture.DbContext.Allergies.Add(Allergy.Create(
            _inpatient.Id, AllergyCategory.Medication, "Penicillin", "Anaphylaxis", AllergySeverity.LifeThreatening,
            AllergyCriticality.High, AllergyVerificationStatus.Confirmed, _provider.Id, DateTimeOffset.UtcNow));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task InpatientCensus_ReturnsOccupiedBedsWithSafetyCounts()
    {
        var handler = new GetInpatientCensusQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetInpatientCensusQuery(null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(_inpatient.Id, item.PatientId);
        Assert.Equal("Medical Ward", item.WardName);
        Assert.Equal("B3", item.BedCode);
        Assert.Equal("Pneumonia", item.AdmittingDiagnosis);
        Assert.Equal("Rana Nasser", item.ResponsibleProviderName);
        Assert.Equal(1, item.ActiveAlertCount);
        Assert.Equal(1, item.CriticalAlertCount);
        Assert.Equal(1, item.ActiveAllergyCount);
    }

    [Fact]
    public async Task UnsignedNoteWorklist_ExcludesSignedNotesAndPutsTheOldestFirst()
    {
        var encounter = Encounter.Create(
            _inpatient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow.AddDays(-3));
        _fixture.DbContext.Encounters.Add(encounter);

        var oldDraft = ClinicalNote.Create(
            _inpatient.Id, encounter.Id, ClinicalNoteType.ProgressNote, "Day 1 progress", "Text", _provider.Id,
            DateTimeOffset.UtcNow.AddDays(-3));
        var newDraft = ClinicalNote.Create(
            _inpatient.Id, encounter.Id, ClinicalNoteType.ProgressNote, "Day 3 progress", "Text", _provider.Id,
            DateTimeOffset.UtcNow.AddDays(-1));
        var signed = ClinicalNote.Create(
            _inpatient.Id, encounter.Id, ClinicalNoteType.ProgressNote, "Admission note", "Text", _provider.Id,
            DateTimeOffset.UtcNow.AddDays(-3));
        signed.Complete();
        signed.Sign(_provider.Id, DateTimeOffset.UtcNow);

        _fixture.DbContext.ClinicalNotes.AddRange(oldDraft, newDraft, signed);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetUnsignedNoteWorklistQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetUnsignedNoteWorklistQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("Day 1 progress", result.Value[0].Title);
        Assert.Equal("Rana Nasser", result.Value[0].AuthorName);
        Assert.Equal("Haddad", result.Value[0].PatientLastName);
    }

    [Fact]
    public async Task DueMedicationWorklist_FlagsOverdueDosesAndIgnoresFutureAndGivenOnes()
    {
        var encounter = Encounter.Create(
            _inpatient.Id, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow.AddDays(-3));
        _fixture.DbContext.Encounters.Add(encounter);

        var order = MedicationOrder.Create(
            _inpatient.Id, encounter.Id, "Amoxicillin", "500 mg", MedicationRoute.Oral, "TDS",
            DateOnly.FromDateTime(DateTime.UtcNow), _provider.Id, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(order);

        var overdue = MedicationAdministration.Create(
            _inpatient.Id, order.Id, "Amoxicillin", DateTimeOffset.UtcNow.AddHours(-2), "500 mg", "Oral");
        var dueSoon = MedicationAdministration.Create(
            _inpatient.Id, order.Id, "Amoxicillin", DateTimeOffset.UtcNow.AddMinutes(20), "500 mg", "Oral");
        var tomorrow = MedicationAdministration.Create(
            _inpatient.Id, order.Id, "Amoxicillin", DateTimeOffset.UtcNow.AddDays(1), "500 mg", "Oral");
        var given = MedicationAdministration.Create(
            _inpatient.Id, order.Id, "Amoxicillin", DateTimeOffset.UtcNow.AddHours(-6), "500 mg", "Oral");
        given.RecordGiven(_provider.Id, DateTimeOffset.UtcNow.AddHours(-6));

        _fixture.DbContext.MedicationAdministrations.AddRange(overdue, dueSoon, tomorrow, given);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetDueMedicationWorklistQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetDueMedicationWorklistQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.True(result.Value[0].IsOverdue);
        Assert.False(result.Value[1].IsOverdue);
        Assert.Equal("Medical Ward", result.Value[0].WardName);
        Assert.Equal("B3", result.Value[0].BedCode);
    }

    public void Dispose() => _fixture.Dispose();
}
