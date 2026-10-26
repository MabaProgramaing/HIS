using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.Adt.Commands.AdmitPatient;
using GreenLand.Application.Features.Emr.Adt.Commands.DischargeAdmission;
using GreenLand.Application.Features.Emr.CarePlans;
using GreenLand.Application.Features.Emr.CarePlans.Commands.CreateCarePlan;
using GreenLand.Application.Features.Emr.CarePlans.DTOs;
using GreenLand.Application.Features.Emr.FollowUps.Commands;
using GreenLand.Application.Features.Emr.FollowUps.Queries;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Application.Features.Emr.OutcomeMeasures;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.OutcomeMeasures;

/// <summary>
/// Rehabilitation outcome measures: scored by the server from complete answers, tied to the admission they were
/// taken in (one admission and one discharge score per instrument per episode), withdrawn rather than edited,
/// and offered only when switched on -- FIM and the MMSE start off until the hospital confirms their licence.
/// </summary>
public class OutcomeMeasureTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 23, 8, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly Guid _patientId;
    private readonly Guid _therapistId;
    private readonly Guid _admissionId;
    private readonly Guid _visitId;
    private readonly Guid _wrongEntryReasonId;

    public OutcomeMeasureTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var therapist = AppUser.Create("pt.sami", "hash", PersonName.Create("Sami", "Nassar"), ContactInfo.Create("sami@example.com"));
        db.AppUsers.Add(therapist);

        var patient = Patient.Create(PersonName.Create("Khalil", "Odeh"), new DateOnly(1958, 4, 2), BiologicalSex.Male);
        var visit = Encounter.Create(patient.Id, EncounterType.Inpatient, "Stroke rehabilitation", "Main", Now);
        db.Patients.Add(patient);
        db.Encounters.Add(visit);

        var ward = Ward.Create("REHAB", "Rehabilitation Ward", "قسم التأهيل");
        var room = Room.Create(ward.Id, "301");
        var bed = Bed.Create(room.Id, "A");
        db.Wards.Add(ward);
        db.Rooms.Add(room);
        db.Beds.Add(bed);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _currentUser.UserId = therapist.Id;
        var admitted = new AdmitPatientCommandHandler(_fixture.UnitOfWork, db, _currentUser, _clock).Handle(
            new AdmitPatientCommand(patient.Id, AdmissionType.Elective, AdmissionSource.Referral, bed.Id, visit.Id),
            CancellationToken.None).GetAwaiter().GetResult();
        Assert.True(admitted.IsSuccess, admitted.IsFailure ? admitted.FirstError.Message : null);
        db.ChangeTracker.Clear();

        var reasons = db.ClinicalCatalogs.Single(c => c.Code == EnteredInError.ReasonCatalog).Id;
        _wrongEntryReasonId = db.ClinicalCatalogItems.First(i => i.CatalogId == reasons).Id;
        _patientId = patient.Id;
        _visitId = visit.Id;
        _therapistId = therapist.Id;
        _admissionId = admitted.Value;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private static List<OutcomeResponseDto> Answers(OutcomeInstrument instrument, decimal score) =>
        [.. instrument.Items().Select(i => new OutcomeResponseDto(i.Code, score, i.Modes?.First().Code))];

    private Task<GreenLand.Application.Common.Models.Result<Guid>> Record(
        string instrument, OutcomeTimepoint timepoint, IReadOnlyList<OutcomeResponseDto> responses, string? context = null)
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return new RecordOutcomeMeasureCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new RecordOutcomeMeasureCommand(_patientId, instrument, timepoint, responses, context), CancellationToken.None);
    }

    private async Task<IReadOnlyList<OutcomeMeasureDto>> List()
    {
        _fixture.DbContext.ChangeTracker.Clear();
        var result = await new ListPatientOutcomeMeasuresQueryHandler(_fixture.DbContext)
            .Handle(new ListPatientOutcomeMeasuresQuery(_patientId), CancellationToken.None);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    [Fact]
    public async Task Fim_IsOffUntilSwitchedOn_TheOthersAreOn()
    {
        var instruments = (await new ListOutcomeInstrumentsQueryHandler(_fixture.DbContext)
            .Handle(new ListOutcomeInstrumentsQuery(), CancellationToken.None)).Value;

        Assert.Equal(
            [("FIM", false), ("BERG", true), ("BARTHEL", true), ("TUG", true), ("MMSE", false), ("MAS", true)],
            instruments.Select(i => (i.Definition.Code, i.IsActive)));

        var refused = await Record("FIM", OutcomeTimepoint.Admission, Answers(OutcomeInstruments.FimInstrument, 3));
        Assert.Equal("OutcomeMeasure.InstrumentInactive", refused.FirstError.Code);

        Assert.True((await new SetOutcomeInstrumentActiveCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetOutcomeInstrumentActiveCommand("FIM", true), CancellationToken.None)).IsSuccess);

        var recorded = await Record("FIM", OutcomeTimepoint.Admission, Answers(OutcomeInstruments.FimInstrument, 3));
        Assert.True(recorded.IsSuccess, recorded.IsFailure ? recorded.FirstError.Message : null);

        var fim = Assert.Single(await List());
        Assert.Equal(54, fim.Total);
        Assert.Equal(39, fim.Subscores["MOTOR"]);
        Assert.Equal(15, fim.Subscores["COGNITIVE"]);
        Assert.Equal("W", fim.Responses.Single(r => r.ItemCode == "L").Mode);
    }

    [Fact]
    public async Task AScore_BelongsToTheAdmission_WhichHoldsOneAdmissionScorePerInstrument()
    {
        var first = await Record("BERG", OutcomeTimepoint.Admission, Answers(OutcomeInstruments.BergInstrument, 1));
        Assert.True(first.IsSuccess);

        var measure = Assert.Single(await List());
        Assert.Equal(_admissionId, measure.AdmissionId);
        Assert.Equal(14, measure.Total);
        Assert.Equal("HIGH-FALL-RISK", measure.BandCode);
        Assert.Equal("Sami Nassar", measure.AssessedByName);
        Assert.Equal("Admission", measure.Timepoint);

        var again = await Record("BERG", OutcomeTimepoint.Admission, Answers(OutcomeInstruments.BergInstrument, 2));
        Assert.Equal("OutcomeMeasure.TimepointTaken", again.FirstError.Code);

        // Interim scores are not limited.
        Assert.True((await Record("BERG", OutcomeTimepoint.Interim, Answers(OutcomeInstruments.BergInstrument, 2))).IsSuccess);
        Assert.True((await Record("BERG", OutcomeTimepoint.Interim, Answers(OutcomeInstruments.BergInstrument, 3))).IsSuccess);

        // A wrong admission score is withdrawn, then taken again.
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await new MarkOutcomeMeasureEnteredInErrorCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new MarkOutcomeMeasureEnteredInErrorCommand(first.Value, _wrongEntryReasonId), CancellationToken.None)).IsSuccess);

        Assert.True((await Record("BERG", OutcomeTimepoint.Admission, Answers(OutcomeInstruments.BergInstrument, 2))).IsSuccess);

        var all = await List();
        Assert.Equal(4, all.Count);
        Assert.NotNull(all.Single(m => m.Id == first.Value).EnteredInErrorAt);
    }

    [Fact]
    public async Task ADischargeScoreTakenAfterTheyLeft_BelongsToTheEpisodeJustEnded()
    {
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await new DischargeAdmissionCommandHandler(_fixture.UnitOfWork, _clock, _fixture.DbContext, _currentUser)
            .Handle(new DischargeAdmissionCommand(_admissionId, EncounterDispositionType.Home), CancellationToken.None)).IsSuccess);

        _clock.UtcNow = Now.AddHours(2);
        var recorded = await Record("TUG", OutcomeTimepoint.Discharge, [new("T1", 14.2m, null), new("T2", 13.8m, null), new("T3", 14.0m, null)], "WALKER");
        Assert.True(recorded.IsSuccess, recorded.IsFailure ? recorded.FirstError.Message : null);

        var tug = Assert.Single(await List());
        Assert.Equal(_admissionId, tug.AdmissionId);
        Assert.Equal(14.0m, tug.Total);
        Assert.Equal("FALL-RISK", tug.BandCode);
        Assert.Equal("WALKER", tug.ContextCode);
    }

    [Fact]
    public async Task IncompleteOrInvalidAnswers_AreRefused_NothingSaved()
    {
        var barthel = OutcomeInstruments.BarthelInstrument;
        var missingStairs = Answers(barthel, 0).Where(r => r.ItemCode != "STAIRS").ToList();

        var incomplete = await Record("BARTHEL", OutcomeTimepoint.Admission, missingStairs);
        Assert.Equal("OutcomeMeasure.Invalid", incomplete.FirstError.Code);
        Assert.Contains("Stairs", incomplete.FirstError.Message);

        var unknown = await Record("MORSE", OutcomeTimepoint.Admission, []);
        Assert.Equal("OutcomeMeasure.UnknownInstrument", unknown.FirstError.Code);

        var tugWithoutAid = await Record("TUG", OutcomeTimepoint.Admission, [new("T1", 9m, null)]);
        Assert.Equal("OutcomeMeasure.Invalid", tugWithoutAid.FirstError.Code);

        Assert.Empty(await List());
    }

    [Fact]
    public async Task Recording_WritesTheTimeline()
    {
        var handler = new OutcomeMeasureRecordedDomainEventHandler(_fixture.DbContext, _clock);
        var id = Guid.NewGuid();

        await handler.Handle(
            new DomainEventNotification<OutcomeMeasureRecordedDomainEvent>(new OutcomeMeasureRecordedDomainEvent(id, _patientId, "Berg", 41m, null)),
            CancellationToken.None);

        var entry = await _fixture.DbContext.ClinicalTimelineEvents
            .SingleAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.OutcomeMeasureRecorded);
        Assert.Equal("Berg recorded: 41", entry.Summary);
        Assert.Equal(nameof(OutcomeMeasure), entry.SourceEntityType);
        Assert.Equal(id, entry.SourceEntityId);
        Assert.NotEqual(Guid.Empty, _therapistId);
    }

    [Fact]
    public async Task AScore_BelongsToTheOpenVisit_AndOnlyToAVisitOfThisPatient()
    {
        Assert.True((await Record("BERG", OutcomeTimepoint.Admission, Answers(OutcomeInstruments.BergInstrument, 2))).IsSuccess);
        Assert.Equal(_visitId, Assert.Single(await List()).EncounterId);

        var otherPatient = Patient.Create(PersonName.Create("Rami", "Saleh"), new DateOnly(1970, 1, 1), BiologicalSex.Male);
        var otherVisit = Encounter.Create(otherPatient.Id, EncounterType.Outpatient, "Clinic", "Main", Now);
        _fixture.DbContext.Patients.Add(otherPatient);
        _fixture.DbContext.Encounters.Add(otherVisit);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var refused = await new RecordOutcomeMeasureCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new RecordOutcomeMeasureCommand(_patientId, "BERG", OutcomeTimepoint.Interim, Answers(OutcomeInstruments.BergInstrument, 3),
                EncounterId: otherVisit.Id),
            CancellationToken.None);
        Assert.Equal("OutcomeMeasure.EncounterNotThePatients", refused.FirstError.Code);
    }

    [Fact]
    public async Task AFollowUp_AsksForMeasures_AndShowsWhichWereTaken()
    {
        var created = await new CreateFollowUpCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateFollowUpCommand(_patientId, "Physiotherapy", new DateOnly(2026, 11, 20), RequiredOutcomeInstruments: ["BERG", "tug"]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);

        var unknown = await new CreateFollowUpCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateFollowUpCommand(_patientId, "Physiotherapy", new DateOnly(2026, 11, 20), RequiredOutcomeInstruments: ["MORSE"]),
            CancellationToken.None);
        Assert.Equal("FollowUp.UnknownInstrument", unknown.FirstError.Code);

        // Taken at the follow-up: the follow-up timepoint, and only that.
        var wrongTimepoint = await new RecordOutcomeMeasureCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new RecordOutcomeMeasureCommand(_patientId, "BERG", OutcomeTimepoint.Interim, Answers(OutcomeInstruments.BergInstrument, 3),
                FollowUpId: created.Value),
            CancellationToken.None);
        Assert.Equal("OutcomeMeasure.Invalid", wrongTimepoint.FirstError.Code);

        _fixture.DbContext.ChangeTracker.Clear();
        var taken = await new RecordOutcomeMeasureCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new RecordOutcomeMeasureCommand(_patientId, "BERG", OutcomeTimepoint.FollowUp, Answers(OutcomeInstruments.BergInstrument, 3),
                FollowUpId: created.Value),
            CancellationToken.None);
        Assert.True(taken.IsSuccess, taken.IsFailure ? taken.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();
        var followUp = Assert.Single((await new ListFollowUpsForPatientQueryHandler(_fixture.DbContext)
            .Handle(new(_patientId), CancellationToken.None)).Value);
        Assert.Equal(["BERG", "TUG"], followUp.RequiredOutcomeInstruments);
        Assert.Equal(["BERG"], followUp.RecordedOutcomeInstruments);
        Assert.Equal(created.Value, Assert.Single(await List()).FollowUpId);

        // The list can be changed while the follow-up is open.
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await new SetFollowUpOutcomeMeasuresCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetFollowUpOutcomeMeasuresCommand(created.Value, ["BARTHEL"]), CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task ACarePlanGoal_IsAScoreOnTheInstrument_FollowedAgainstThePatientsScores()
    {
        var berg = OutcomeInstruments.BergInstrument;
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await new RecordOutcomeMeasureCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new RecordOutcomeMeasureCommand(_patientId, "BERG", OutcomeTimepoint.Admission, Answers(berg, 1), AssessedAt: Now.AddDays(-10)),
            CancellationToken.None)).IsSuccess);

        var offScale = await new CreateCarePlanCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser).Handle(
            new CreateCarePlanCommand(_patientId, "Falls", "Walk safely", "Balance training", null, null, null, null, null, null,
                OutcomeInstrumentCode: "BERG", OutcomeTargetScore: 60),
            CancellationToken.None);
        Assert.Equal("CarePlan.InvalidTarget", offScale.FirstError.Code);

        _fixture.DbContext.ChangeTracker.Clear();
        var plan = await new CreateCarePlanCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser).Handle(
            new CreateCarePlanCommand(_patientId, "Falls", "Walk safely", "Balance training", null, null, null, null, null, null,
                OutcomeInstrumentCode: "BERG", OutcomeTargetScore: 45, OutcomeTargetDate: new DateOnly(2026, 11, 30)),
            CancellationToken.None);
        Assert.True(plan.IsSuccess, plan.IsFailure ? plan.FirstError.Message : null);

        async Task<CarePlanOutcomeTargetDto?> Target()
        {
            _fixture.DbContext.ChangeTracker.Clear();
            var dto = new CarePlanDto(plan.Value, _patientId, null, "Falls", "Walk safely", null, "Balance training", null, null, null, null,
                null, null, null, null, "Active", _therapistId);
            return (await CarePlanOutcomeTarget.WithProgressAsync(_fixture.DbContext, [dto], CancellationToken.None)).Single().OutcomeTarget;
        }

        var before = await Target();
        Assert.NotNull(before);
        Assert.Equal(14, before.BaselineScore);
        Assert.Equal(14, before.LatestScore);
        Assert.False(before.Reached);

        // The plan's creation time comes from the audit stamp, not the test clock: the next score is taken
        // after it, so it is progress against the goal rather than part of the baseline.
        var planCreatedAt = (await _fixture.DbContext.CarePlans.AsNoTracking().SingleAsync(c => c.Id == plan.Value)).CreatedAt;
        _clock.UtcNow = planCreatedAt.AddHours(1);
        Assert.True((await Record("BERG", OutcomeTimepoint.Interim, Answers(berg, 4))).IsSuccess);
        var after = await Target();
        Assert.Equal(14, after!.BaselineScore);
        Assert.Equal(56, after.LatestScore);
        Assert.True(after.Reached);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await new SetCarePlanOutcomeTargetCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SetCarePlanOutcomeTargetCommand(plan.Value, null, null, null), CancellationToken.None)).IsSuccess);
        Assert.Null(await Target());
    }

    [Fact]
    public async Task Ashworth_GradesOnlyTheMusclesExamined_WithoutATotal_AndIsNoCarePlanGoal()
    {
        var recorded = await Record("MAS", OutcomeTimepoint.Admission, [new("ELBOW-FLEX-R", 2m, null), new("ANKLE-PF-R", 1.5m, null)]);
        Assert.True(recorded.IsSuccess, recorded.IsFailure ? recorded.FirstError.Message : null);

        var mas = Assert.Single(await List());
        Assert.Null(mas.Total);
        Assert.Null(mas.BandCode);
        Assert.Equal([("ANKLE-PF-R", 1.5m), ("ELBOW-FLEX-R", 2m)], mas.Responses.Select(r => (r.ItemCode, r.Value)));

        var nothingGraded = await Record("MAS", OutcomeTimepoint.Interim, []);
        Assert.True(nothingGraded.IsFailure);

        _fixture.DbContext.ChangeTracker.Clear();
        var goal = await new CreateCarePlanCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser).Handle(
            new CreateCarePlanCommand(_patientId, "Spasticity", "Reduce tone", "Stretching", null, null, null, null, null, null,
                OutcomeInstrumentCode: "MAS", OutcomeTargetScore: 1),
            CancellationToken.None);
        Assert.Equal("CarePlan.InvalidTarget", goal.FirstError.Code);
    }

    [Fact]
    public async Task AProfileMeasure_TellsTheTimelineHowMuchWasGraded()
    {
        await new OutcomeMeasureRecordedDomainEventHandler(_fixture.DbContext, _clock).Handle(
            new DomainEventNotification<OutcomeMeasureRecordedDomainEvent>(
                new OutcomeMeasureRecordedDomainEvent(Guid.NewGuid(), _patientId, "MAS", null, null, gradedItems: 3)),
            CancellationToken.None);

        var entry = await _fixture.DbContext.ClinicalTimelineEvents
            .SingleAsync(e => e.PatientId == _patientId && e.EventType == ClinicalTimelineEventTypes.OutcomeMeasureRecorded);
        Assert.Equal("MAS recorded: 3 graded", entry.Summary);
    }
}
