using GreenLand.Application.Features.Emr.PhysiotherapyAssessments;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.PhysiotherapyAssessments;

/// <summary>The physiotherapy assessment recorded when a visit opens: stored whole, once per visit, under the form's rules.</summary>
public class PhysiotherapyAssessmentTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 26, 7, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(Now);
    private readonly Guid _patientId;
    private readonly Guid _encounterId;

    public PhysiotherapyAssessmentTests()
    {
        var db = _fixture.DbContext;
        var therapist = AppUser.Create("pt.sami", "hash", PersonName.Create("Sami", "Nassar"), ContactInfo.Create("sami@example.com"));
        var patient = Patient.Create(PersonName.Create("Omar", "Khalil"), new DateOnly(1985, 1, 1), BiologicalSex.Male);
        var visit = Encounter.Create(patient.Id, EncounterType.Outpatient, "Knee pain", "Main", Now);
        db.AppUsers.Add(therapist);
        db.Patients.Add(patient);
        db.Encounters.Add(visit);
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _currentUser.UserId = therapist.Id;
        _patientId = patient.Id;
        _encounterId = visit.Id;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private static PainSite Site(BodyView view = BodyView.Anterior) =>
        new(view, 0.4m, 0.3m, 0.05m, new DurationValue(3, DurationUnit.Days), [PainCharacter.Sharp, PainCharacter.Burning], 2, 6, 8, "Worse on stairs", 7);

    private static PhysiotherapyAssessmentContent Content(PainAssessment? pain = null, PastHistory? past = null, PhysioMedicalHistory? medical = null) =>
        new(
            new SubjectiveExamination(
                new PresentHistory(new DurationValue(2, DurationUnit.Months), "Fell from stairs", ModeOfOnset.Traumatic, ConditionCourse.Improved),
                pain ?? new PainAssessment(false, [Site(), Site(BodyView.Posterior)], true, "Stiffness")),
            past, null, null, medical, null, "Independent with a cane", null, "Right knee pain", null,
            new Goals("Reduce pain", "Return to work"), "Exercise therapy", "Quadriceps sets daily");

    private Task<GreenLand.Application.Common.Models.Result<Guid>> Record(PhysiotherapyAssessmentContent content) =>
        new RecordPhysiotherapyAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new RecordPhysiotherapyAssessmentCommand(_encounterId, content), CancellationToken.None);

    private async Task<PhysiotherapyAssessmentDto> Read()
    {
        _fixture.DbContext.ChangeTracker.Clear();
        var result = await new GetPhysiotherapyAssessmentQueryHandler(_fixture.DbContext)
            .Handle(new GetPhysiotherapyAssessmentQuery(_encounterId), CancellationToken.None);
        return result.Value;
    }

    [Fact]
    public async Task AnAssessment_IsStoredWithItsVisit_AndReadsBackSectionBySection()
    {
        var result = await Record(Content());

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var stored = await Read();
        Assert.Equal(_patientId, stored.PatientId);
        Assert.Equal(PhysiotherapyAssessment.CurrentSchemaVersion, stored.SchemaVersion);
        Assert.Equal(ModeOfOnset.Traumatic, stored.Content.Subjective!.PresentHistory!.ModeOfOnset);
        Assert.Equal(2, stored.Content.Subjective.Pain!.Sites!.Count);
        Assert.Equal([PainCharacter.Sharp, PainCharacter.Burning], stored.Content.Subjective.Pain.Sites[0].Character);
        Assert.Equal("Return to work", stored.Content.Goals!.LongTerm);
    }

    [Fact]
    public async Task PainNotApplicable_KeepsNoSocrateAnswers()
    {
        await Record(Content(new PainAssessment(true, [Site()], true, "Stiffness")));

        var pain = (await Read()).Content.Subjective!.Pain!;
        Assert.True(pain.NotApplicable);
        Assert.Null(pain.Sites);
        Assert.Null(pain.Radiation);
        Assert.Null(pain.AssociatedSymptoms);
    }

    [Fact]
    public async Task AnExplanation_IsKeptOnlyBehindAYes()
    {
        var past = new PastHistory(false, false, BloodPressureStatus.Normal, DiabetesStatus.NotDiabetic,
            new YesNoExplained(false, "should be dropped"), new YesNoExplained(true, "Tibia fracture 2019"), null);
        var medical = new PhysioMedicalHistory(null, null, PhysioAllergyAnswer.Unknown, "should be dropped");

        await Record(Content(past: past, medical: medical));

        var content = (await Read()).Content;
        Assert.Null(content.PastHistory!.CardiacProblems!.Explanation);
        Assert.Equal("Tibia fracture 2019", content.PastHistory.PreviousInjuriesFractures!.Explanation);
        Assert.Null(content.MedicalHistory!.AllergyCause);
    }

    [Fact]
    public async Task AVisit_HasOneAssessment()
    {
        await Record(Content());

        var again = await Record(Content());

        Assert.Equal("PhysiotherapyAssessment.AlreadyRecorded", again.FirstError.Code);
    }

    [Fact]
    public void TheValidator_RefusesOutOfRangeScoresAndCircles()
    {
        var bad = Site() with { MorningNprs = 0, SeverityNprs = 11, Radius = 0.9m, X = 1.5m };
        var validator = new RecordPhysiotherapyAssessmentCommandValidator();

        var result = validator.Validate(new RecordPhysiotherapyAssessmentCommand(_encounterId, Content(new PainAssessment(false, [bad], null, null))));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName.EndsWith(nameof(PainSite.MorningNprs)));
        Assert.Contains(result.Errors, e => e.PropertyName.EndsWith(nameof(PainSite.SeverityNprs)));
        Assert.Contains(result.Errors, e => e.PropertyName.EndsWith(nameof(PainSite.Radius)));
        Assert.Contains(result.Errors, e => e.PropertyName.EndsWith(nameof(PainSite.X)));
    }

    [Fact]
    public void TheValidator_RefusesAnUndefinedOption_AndOverlongText()
    {
        var validator = new RecordPhysiotherapyAssessmentCommandValidator();
        var content = Content() with { TreatmentPlan = new string('x', PhysiotherapyAssessmentDocument.MaxTextLength + 1) };
        var undefined = Content() with { Objective = new ObjectiveExamination(null, null, null, null, (EndFeel)42, null, null, null, null, null, null, null, null, null, null, null, null) };

        Assert.False(validator.Validate(new RecordPhysiotherapyAssessmentCommand(_encounterId, content)).IsValid);
        Assert.False(validator.Validate(new RecordPhysiotherapyAssessmentCommand(_encounterId, undefined)).IsValid);
        Assert.True(validator.Validate(new RecordPhysiotherapyAssessmentCommand(_encounterId, Content())).IsValid);
    }
}
