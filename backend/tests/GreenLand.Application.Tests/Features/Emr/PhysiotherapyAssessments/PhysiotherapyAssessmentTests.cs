using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Application.Features.Emr.PhysiotherapyAssessments;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.PhysiotherapyAssessments;

/// <summary>
/// Physiotherapy assessments: an initial assessment opened from the visit's complaint, saved as a draft that is
/// checked against the reference catalogs on every save, signed once it says why the patient came and where it
/// hurts, and followed by reassessments that start from the last signed one.
/// </summary>
public class PhysiotherapyAssessmentTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 26, 8, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly Guid _patientId;
    private readonly Guid _otherPatientId;
    private readonly Guid _visitId;

    public PhysiotherapyAssessmentTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var therapist = AppUser.Create("pt.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        db.AppUsers.Add(therapist);

        var patient = Patient.Create(PersonName.Create("Mohammed", "Ahmad"), new DateOnly(1994, 3, 12), BiologicalSex.Male);
        var other = Patient.Create(PersonName.Create("Sara", "Odeh"), new DateOnly(1980, 1, 1), BiologicalSex.Female);
        var visit = Encounter.Create(patient.Id, EncounterType.Outpatient, "Knee pain", "Main", Now, chiefComplaint: "Right knee pain on stairs");
        db.Patients.AddRange(patient, other);
        db.Encounters.Add(visit);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _currentUser.UserId = therapist.Id;
        _patientId = patient.Id;
        _otherPatientId = other.Id;
        _visitId = visit.Id;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private Guid Item(string catalog, string code)
    {
        var catalogId = _fixture.DbContext.ClinicalCatalogs.AsNoTracking().Single(c => c.Code == catalog).Id;
        return _fixture.DbContext.ClinicalCatalogItems.AsNoTracking().Single(i => i.CatalogId == catalogId && i.Code == code).Id;
    }

    private Task<GreenLand.Application.Common.Models.Result<Guid>> Start()
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return new StartPhysiotherapyAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new StartPhysiotherapyAssessmentCommand(_patientId), CancellationToken.None);
    }

    private Task<GreenLand.Application.Common.Models.Result> Save(Guid id, PhysiotherapyAssessmentContent content)
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return new SavePhysiotherapyAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new SavePhysiotherapyAssessmentCommand(id, content), CancellationToken.None);
    }

    private Task<GreenLand.Application.Common.Models.Result> Finalize(Guid id)
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return new FinalizePhysiotherapyAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new FinalizePhysiotherapyAssessmentCommand(id), CancellationToken.None);
    }

    private async Task<IReadOnlyList<PhysiotherapyAssessmentDto>> List()
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return (await new ListPatientPhysiotherapyAssessmentsQueryHandler(_fixture.DbContext)
            .Handle(new ListPatientPhysiotherapyAssessmentsQuery(_patientId), CancellationToken.None)).Value;
    }

    private PhysiotherapyAssessmentContent Knee(int activityNprs) => new(
        new PhysioSubjective("Right knee pain on stairs", new PhysioDuration(3, DurationUnit.Months), OnsetMode.Traumatic, "Twisted playing football"),
        new PhysioPain(
            Sites: [new PainSite(BodyChartView.Anterior, 0.39m, 0.73m, 0.035m, "KNEE-R",
                CharacterIds: [Item(PhysiotherapyReference.Catalogs.PainCharacter, "SHARP")], MorningNprs: 4, ActivityNprs: activityNprs,
                AggravatingIds: [Item(PhysiotherapyReference.Catalogs.PainAggravating, "STAIRS")])],
            Radiation: false),
        Objective: new PhysioObjective(
            Rom: [new RomEntry("KNEE-FLEX", BodySide.Right, 105, 115, EndFeel.Spasm)],
            SpecialTests: [new SpecialTestEntry(Item(PhysiotherapyReference.Catalogs.SpecialTest, "KNEE-LACHMAN"), BodySide.Right, SpecialTestResult.Positive)]));

    [Fact]
    public async Task AnInitialAssessment_OpensOnTheVisit_WithItsComplaint_AndIsSignedOnce()
    {
        var started = await Start();
        Assert.True(started.IsSuccess, started.IsFailure ? started.FirstError.Message : null);

        var draft = Assert.Single(await List());
        Assert.Equal(("Initial", "Draft", _visitId), (draft.Kind, draft.Status, draft.EncounterId));
        Assert.Equal("Right knee pain on stairs", draft.Content.Subjective?.ChiefComplaint);

        Assert.Equal("PhysiotherapyAssessment.Incomplete", (await Finalize(started.Value)).FirstError.Code);

        Assert.True((await Save(started.Value, Knee(7))).IsSuccess);
        Assert.True((await Finalize(started.Value)).IsSuccess);

        var final = Assert.Single(await List());
        Assert.Equal("Final", final.Status);
        Assert.Equal(7, final.Content.Pain!.Sites![0].ActivityNprs);
        Assert.Equal("Lina Saad", final.AssessedByName);
        Assert.Equal("PhysiotherapyAssessment.Final", (await Save(started.Value, Knee(5))).FirstError.Code);
    }

    [Fact]
    public async Task OneDraftAtATime()
    {
        Assert.True((await Start()).IsSuccess);
        Assert.Equal("PhysiotherapyAssessment.DraftOpen", (await Start()).FirstError.Code);
    }

    [Fact]
    public async Task AReassessment_StartsFromTheLastSignedAssessment()
    {
        var initial = (await Start()).Value;
        await Save(initial, Knee(7));
        await Finalize(initial);

        _clock.UtcNow = Now.AddDays(7);
        var next = await Start();
        Assert.True(next.IsSuccess);

        var reassessment = (await List()).Single(a => a.Id == next.Value);
        Assert.Equal(("Reassessment", initial), (reassessment.Kind, reassessment.PreviousAssessmentId));
        Assert.Equal(7, reassessment.Content.Pain!.Sites![0].ActivityNprs);
        Assert.Equal(105, reassessment.Content.Objective!.Rom![0].Active);
    }

    [Fact]
    public async Task ACodedValue_MustComeFromItsOwnActiveCatalog()
    {
        var id = (await Start()).Value;

        // A pain character offered as an aggravating factor.
        var wrongCatalog = Knee(6) with
        {
            Pain = new PhysioPain(Sites: [new PainSite(BodyChartView.Anterior, 0.4m, 0.7m, 0.03m, "KNEE-R",
                AggravatingIds: [Item(PhysiotherapyReference.Catalogs.PainCharacter, "SHARP")])]),
        };
        Assert.Equal("ClinicalReference.InvalidItem", (await Save(id, wrongCatalog)).FirstError.Code);

        var outOfRange = Knee(11);
        Assert.Equal("PhysiotherapyAssessment.Invalid", (await Save(id, outOfRange)).FirstError.Code);
    }

    [Fact]
    public async Task AGoal_LinksOnlyToThisPatientsCarePlan()
    {
        var id = (await Start()).Value;
        var theirs = CarePlan.Create(_otherPatientId, "Falls", "Walk", "Balance", _currentUser.UserId!.Value);
        _fixture.DbContext.CarePlans.Add(theirs);
        await _fixture.DbContext.SaveChangesAsync();

        var content = Knee(6) with { Plan = new PhysioPlan(Goals: [new PhysioGoal("Knee flexion 130°", GoalTerm.Short, CarePlanId: theirs.Id)]) };
        Assert.Equal("PhysiotherapyAssessment.CarePlanNotThePatients", (await Save(id, content)).FirstError.Code);
    }

    [Fact]
    public async Task ADraftIsDiscarded_ASignedOneIsWithdrawnWithAReason()
    {
        var draft = (await Start()).Value;
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await new DiscardPhysiotherapyAssessmentDraftCommandHandler(_fixture.UnitOfWork, _fixture.DbContext)
            .Handle(new DiscardPhysiotherapyAssessmentDraftCommand(draft), CancellationToken.None)).IsSuccess);
        Assert.Empty(await List());

        var signed = (await Start()).Value;
        await Save(signed, Knee(5));
        await Finalize(signed);

        var reasons = _fixture.DbContext.ClinicalCatalogs.AsNoTracking().Single(c => c.Code == EnteredInError.ReasonCatalog).Id;
        var reason = _fixture.DbContext.ClinicalCatalogItems.AsNoTracking().First(i => i.CatalogId == reasons).Id;
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await new MarkPhysiotherapyAssessmentEnteredInErrorCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new MarkPhysiotherapyAssessmentEnteredInErrorCommand(signed, reason), CancellationToken.None)).IsSuccess);

        Assert.NotNull(Assert.Single(await List()).EnteredInErrorAt);

        // A withdrawn assessment is not where the next one starts from: it starts afresh.
        var next = await Start();
        Assert.Equal("Initial", (await List()).Single(a => a.Id == next.Value).Kind);
    }

    [Fact]
    public async Task Signing_WritesTheTimeline()
    {
        await new PhysiotherapyAssessmentFinalizedDomainEventHandler(_fixture.DbContext, _clock).Handle(
            new DomainEventNotification<PhysiotherapyAssessmentFinalizedDomainEvent>(
                new PhysiotherapyAssessmentFinalizedDomainEvent(Guid.NewGuid(), _patientId, PhysiotherapyAssessmentKind.Reassessment, _visitId)),
            CancellationToken.None);

        var entry = await _fixture.DbContext.ClinicalTimelineEvents.SingleAsync(e => e.PatientId == _patientId);
        Assert.Equal(ClinicalTimelineEventTypes.PhysiotherapyAssessmentFinalized, entry.EventType);
        Assert.Equal("Physiotherapy reassessment signed", entry.Summary);
    }
}
