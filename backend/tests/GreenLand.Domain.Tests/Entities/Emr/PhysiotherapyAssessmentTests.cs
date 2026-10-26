using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Tests.Entities.Emr;

/// <summary>
/// A physiotherapy assessment is written as a draft and signed off once; a signed one is never edited, only
/// withdrawn. Its content is checked against the fixed reference lists and the clinical ranges before it is kept.
/// </summary>
public class PhysiotherapyAssessmentTests
{
    private static PhysiotherapyAssessment Draft(Guid? previous = null) =>
        PhysiotherapyAssessment.Start(Guid.NewGuid(), null, previous, "{}", Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void ADraft_IsChanged_ThenSigned_ThenOnlyWithdrawn()
    {
        var assessment = Draft();
        Assert.Equal(PhysiotherapyAssessmentKind.Initial, assessment.Kind);
        Assert.Equal(PhysiotherapyAssessmentStatus.Draft, assessment.Status);

        assessment.SaveDraft("{\"pain\":{\"notApplicable\":true}}");
        assessment.Finalize(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(PhysiotherapyAssessmentStatus.Final, assessment.Status);
        Assert.IsType<PhysiotherapyAssessmentFinalizedDomainEvent>(Assert.Single(assessment.DomainEvents));
        Assert.Throws<InvalidOperationException>(() => assessment.SaveDraft("{}"));
        Assert.Throws<InvalidOperationException>(() => assessment.Finalize(Guid.NewGuid(), DateTimeOffset.UtcNow));

        assessment.MarkEnteredInError(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "Wrong patient");
        Assert.True(assessment.IsEnteredInError);
        Assert.Throws<InvalidOperationException>(() =>
            assessment.MarkEnteredInError(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "again"));
    }

    [Fact]
    public void ADraft_IsDiscarded_NotWithdrawn()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Draft().MarkEnteredInError(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "Wrong patient"));
    }

    [Fact]
    public void AReassessment_RemembersTheAssessmentItStartedFrom()
    {
        var previous = Guid.NewGuid();
        var assessment = Draft(previous);

        Assert.Equal(PhysiotherapyAssessmentKind.Reassessment, assessment.Kind);
        Assert.Equal(previous, assessment.PreviousAssessmentId);
    }

    [Fact]
    public void ValidContent_HasNoProblems()
    {
        var content = new PhysiotherapyAssessmentContent(
            new PhysioSubjective("Knee pain on stairs", new PhysioDuration(3, DurationUnit.Months), OnsetMode.Traumatic, "Twisted playing football", ConditionCourse.Stationary),
            new PhysioPain(Sites: [new PainSite(BodyChartView.Anterior, 0.39m, 0.73m, 0.035m, "KNEE-R", MorningNprs: 4, ActivityNprs: 7, NightNprs: 3)], Radiation: false),
            new PhysioHistory(BloodPressure: BloodPressureStatus.Normal, Surgeries: new YesNoNote(true, "Appendectomy 2010")),
            new PhysioObjective(
                Rom: [new RomEntry("KNEE-FLEX", BodySide.Right, 105, 115, EndFeel.Spasm), new RomEntry("LUMBAR-FLEX", null, 60, null, null)],
                Mmt: [new MmtEntry("KNEE-EXT", BodySide.Right, 4), new MmtEntry("TRUNK-FLEX", null, 5)],
                Reflexes: [new ReflexEntry("PATELLAR", BodySide.Right, 2), new ReflexEntry("BABINSKI", BodySide.Right, 0)]),
            new PhysioPlan("Anterior knee pain", Goals: [new PhysioGoal("Knee flexion 130°", GoalTerm.Short)], SessionsPerWeek: 3, Weeks: 6));

        Assert.Empty(content.Problems());
    }

    [Theory]
    [MemberData(nameof(InvalidContent))]
    public void InvalidContent_IsNamed(PhysiotherapyAssessmentContent content, string problem)
    {
        Assert.Contains(content.Problems(), p => p.Contains(problem, StringComparison.Ordinal));
    }

    public static TheoryData<PhysiotherapyAssessmentContent, string> InvalidContent() => new()
    {
        { new(Pain: new PhysioPain(Sites: [new PainSite(BodyChartView.Anterior, 0.5m, 0.5m, 0.03m, "KNEE-R", ActivityNprs: 11)])), "NPRS" },
        { new(Pain: new PhysioPain(Sites: [new PainSite(BodyChartView.Anterior, 1.4m, 0.5m, 0.03m, "KNEE-R")])), "lies on the body chart" },
        { new(Pain: new PhysioPain(Sites: [new PainSite(BodyChartView.Anterior, 0.5m, 0.5m, 0.03m, "ELBOW-X")])), "not a body region" },
        { new(Pain: new PhysioPain(NotApplicable: true, Sites: [new PainSite(BodyChartView.Anterior, 0.5m, 0.5m, 0.03m, "KNEE-R")])), "not applicable" },
        { new(Objective: new PhysioObjective(Rom: [new RomEntry("KNEE-TWIST", BodySide.Right, 10, null, null)])), "not a measured movement" },
        { new(Objective: new PhysioObjective(Rom: [new RomEntry("KNEE-FLEX", null, 100, null, null)])), "per side" },
        { new(Objective: new PhysioObjective(Rom: [new RomEntry("LUMBAR-FLEX", BodySide.Left, 60, null, null)])), "once" },
        { new(Objective: new PhysioObjective(Mmt: [new MmtEntry("KNEE-EXT", BodySide.Left, 6)])), "Oxford grade" },
        { new(Objective: new PhysioObjective(Reflexes: [new ReflexEntry("BABINSKI", BodySide.Left, 2)])), "Babinski grade" },
        { new(History: new PhysioHistory(Surgeries: new YesNoNote(false, "none"))), "behind a Yes" },
        { new(Plan: new PhysioPlan(Goals: [new PhysioGoal(" ", GoalTerm.Long)])), "goal says something" },
        { new(Plan: new PhysioPlan(SessionsPerWeek: 0)), "Sessions a week" },
    };

    [Fact]
    public void TheContent_NamesEachCatalogItWorksFrom()
    {
        var character = Guid.NewGuid();
        var test = Guid.NewGuid();
        var content = new PhysiotherapyAssessmentContent(
            Pain: new PhysioPain(Sites: [new PainSite(BodyChartView.Posterior, 0.5m, 0.45m, 0.04m, "LOWER-BACK", CharacterIds: [character])]),
            Objective: new PhysioObjective(SpecialTests: [new SpecialTestEntry(test, BodySide.Right, SpecialTestResult.Positive)]));

        Assert.Equal(
            [(PhysiotherapyReference.Catalogs.PainCharacter, character), (PhysiotherapyReference.Catalogs.SpecialTest, test)],
            content.CatalogReferences());
    }

    [Fact]
    public void TheReferenceLists_AreWellFormed()
    {
        Assert.All(new[] { PhysiotherapyReference.RomMovements.Select(m => m.Code), PhysiotherapyReference.MmtMuscles.Select(m => m.Code),
            PhysiotherapyReference.Reflexes.Select(r => r.Code), PhysiotherapyReference.BodyRegions.Select(r => r.Code) },
            codes => Assert.Equal(codes.Count(), codes.Distinct().Count()));
        Assert.All(PhysiotherapyReference.RomMovements, m => Assert.InRange(m.NormalDegrees, 0, 180));
        Assert.Equal(135, PhysiotherapyReference.FindMovement("KNEE-FLEX")!.NormalDegrees);
        Assert.Contains(PhysiotherapyReference.BodyRegions, r => r.Code == "KNEE-L" && r.NameAr == "الركبة — يسار");
    }
}
