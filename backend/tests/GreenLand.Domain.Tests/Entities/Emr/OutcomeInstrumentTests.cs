using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

/// <summary>
/// The rehabilitation instruments score exactly as published: every item, its allowed scores, the
/// subtotals and the interpretation bands at their boundaries. An incomplete or out-of-range set of answers is
/// refused rather than scored.
/// </summary>
public class OutcomeInstrumentTests
{
    private static List<OutcomeResponse> All(OutcomeInstrument instrument, Func<OutcomeItem, decimal> score, Func<OutcomeItem, string?>? mode = null) =>
        [.. instrument.Items().Select(i => new OutcomeResponse(i.Code, score(i), mode?.Invoke(i)))];

    private static string? FimMode(OutcomeItem item) => item.Modes?.First().Code;

    [Fact]
    public void Fim_Has18Items_ScoredOneToSeven_WithMotorAndCognitiveSubtotals()
    {
        var fim = OutcomeInstruments.FimInstrument;

        Assert.Equal(18, fim.Items().Count());
        Assert.All(fim.Items(), i => Assert.Equal([1m, 2, 3, 4, 5, 6, 7], i.Options.Select(o => o.Value).Order()));
        Assert.True(fim.RequiresLicence);
        Assert.False(fim.DefaultActive);

        var lowest = OutcomeInstruments.Score(fim, All(fim, _ => 1, FimMode), null);
        Assert.Equal(18, lowest.Total);
        Assert.Equal(13, lowest.Subscores["MOTOR"]);
        Assert.Equal(5, lowest.Subscores["COGNITIVE"]);

        var highest = OutcomeInstruments.Score(fim, All(fim, _ => 7, FimMode), null);
        Assert.Equal(126, highest.Total);
        Assert.Equal(91, highest.Subscores["MOTOR"]);
        Assert.Equal(35, highest.Subscores["COGNITIVE"]);
        Assert.Null(highest.Band);
    }

    [Fact]
    public void Fim_LocomotionAndCommunication_NeedTheirMode()
    {
        var fim = OutcomeInstruments.FimInstrument;

        Assert.Equal(["L", "N", "O"], fim.Items().Where(i => i.Modes is { Count: > 0 }).Select(i => i.Code));
        var error = Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(fim, All(fim, _ => 4), null));
        Assert.Contains("mode", error.Message);
    }

    [Fact]
    public void Fim_LeavesNoBlanks()
    {
        var fim = OutcomeInstruments.FimInstrument;
        var missingMemory = All(fim, _ => 4, FimMode).Where(r => r.ItemCode != "R").ToList();

        var error = Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(fim, missingMemory, null));
        Assert.Contains("Memory", error.Message);
    }

    [Theory]
    [InlineData(0, "HIGH-FALL-RISK")]
    [InlineData(20, "HIGH-FALL-RISK")]
    [InlineData(21, "MEDIUM-FALL-RISK")]
    [InlineData(40, "MEDIUM-FALL-RISK")]
    [InlineData(41, "LOW-FALL-RISK")]
    [InlineData(56, "LOW-FALL-RISK")]
    public void Berg_Bands(int total, string band)
    {
        Assert.Equal(band, OutcomeInstruments.BergInstrument.BandFor(total)?.Code);
    }

    [Fact]
    public void Berg_Has14ItemsScoredZeroToFour_Max56()
    {
        var berg = OutcomeInstruments.BergInstrument;

        Assert.Equal(14, berg.Items().Count());
        Assert.Equal(56, OutcomeInstruments.Score(berg, All(berg, _ => 4), null).Total);
        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(berg, All(berg, _ => 5), null));
    }

    [Fact]
    public void Barthel_ItemsAllowOnlyTheirPublishedScores_Max100()
    {
        var barthel = OutcomeInstruments.BarthelInstrument;
        var max = OutcomeInstruments.Score(barthel, All(barthel, i => i.Options.Max(o => o.Value)), null);

        Assert.Equal(10, barthel.Items().Count());
        Assert.Equal(100, max.Total);
        Assert.Equal("INDEPENDENT", max.Band?.Code);
        Assert.Equal([0m, 5], barthel.Items().Single(i => i.Code == "BATHING").Options.Select(o => o.Value));
        Assert.Equal([0m, 5, 10, 15], barthel.Items().Single(i => i.Code == "TRANSFERS").Options.Select(o => o.Value));

        // 10 is not a bathing score.
        var invalid = All(barthel, i => i.Code == "BATHING" ? 10 : 0);
        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(barthel, invalid, null));
    }

    [Theory]
    [InlineData(0, "TOTAL-DEPENDENCY")]
    [InlineData(20, "TOTAL-DEPENDENCY")]
    [InlineData(21, "SEVERE-DEPENDENCY")]
    [InlineData(60, "SEVERE-DEPENDENCY")]
    [InlineData(61, "MODERATE-DEPENDENCY")]
    [InlineData(90, "MODERATE-DEPENDENCY")]
    [InlineData(95, "SLIGHT-DEPENDENCY")]
    [InlineData(100, "INDEPENDENT")]
    public void Barthel_Bands(int total, string band)
    {
        Assert.Equal(band, OutcomeInstruments.BarthelInstrument.BandFor(total)?.Code);
    }

    [Fact]
    public void Tug_IsTheMeanOfTheTrials_WithTheWalkingAid_AndTwelveSecondsIsTheFallRiskCutOff()
    {
        var tug = OutcomeInstruments.TugInstrument;

        var quick = OutcomeInstruments.Score(tug, [new("T1", 10.2m), new("T2", 11.0m), new("T3", 11.9m)], "NONE");
        Assert.Equal(11.0m, quick.Total);
        Assert.Equal("NORMAL", quick.Band?.Code);

        var slow = OutcomeInstruments.Score(tug, [new("T1", 12m), new("T2", 12m)], "WALKER");
        Assert.Equal(12m, slow.Total);
        Assert.Equal("FALL-RISK", slow.Band?.Code);
    }

    [Fact]
    public void Tug_NeedsATrialAndTheAid()
    {
        var tug = OutcomeInstruments.TugInstrument;

        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(tug, [], "NONE"));
        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(tug, [new("T1", 9m)], null));
        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(tug, [new("T1", 0m)], "NONE"));
    }

    [Fact]
    public void Mmse_Has11Tasks_WorthThirtyPoints_AndStartsOffForItsLicence()
    {
        var mmse = OutcomeInstruments.MmseInstrument;

        Assert.Equal(11, mmse.Items().Count());
        Assert.Equal(30, mmse.Items().Sum(i => i.Options.Max(o => o.Value)));
        Assert.All(mmse.Items(), i => Assert.Equal(0, i.Options.Min(o => o.Value)));
        Assert.Equal(
            new Dictionary<string, decimal>
            {
                ["ORIENT-TIME"] = 5, ["ORIENT-PLACE"] = 5, ["REGISTRATION"] = 3, ["ATTENTION"] = 5, ["RECALL"] = 3,
                ["NAMING"] = 2, ["REPETITION"] = 1, ["COMMAND"] = 3, ["READING"] = 1, ["WRITING"] = 1, ["COPYING"] = 1,
            },
            mmse.Items().ToDictionary(i => i.Code, i => i.Options.Max(o => o.Value)));
        Assert.True(mmse.RequiresLicence);
        Assert.False(mmse.DefaultActive);

        Assert.Equal(30, OutcomeInstruments.Score(mmse, All(mmse, i => i.Options.Max(o => o.Value)), null).Total);
        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(mmse, All(mmse, _ => 4), null));
    }

    [Theory]
    [InlineData(0, "SEVERE-COGNITIVE")]
    [InlineData(9, "SEVERE-COGNITIVE")]
    [InlineData(10, "MODERATE-COGNITIVE")]
    [InlineData(17, "MODERATE-COGNITIVE")]
    [InlineData(18, "MILD-COGNITIVE")]
    [InlineData(23, "MILD-COGNITIVE")]
    [InlineData(24, "NORMAL-COGNITION")]
    [InlineData(30, "NORMAL-COGNITION")]
    public void Mmse_Bands(int total, string band)
    {
        Assert.Equal(band, OutcomeInstruments.MmseInstrument.BandFor(total)?.Code);
    }

    [Fact]
    public void Ashworth_GradesEachMuscleGroupPerSide_WithOnePlus_AndHasNoTotal()
    {
        var mas = OutcomeInstruments.MasInstrument;

        Assert.Equal(OutcomeInstrumentKind.Profile, mas.Kind);
        Assert.False(mas.HasTotal);
        Assert.True(mas.DefaultActive);
        Assert.Equal(14, mas.Items().Count());
        Assert.All(mas.Items(), i => Assert.Equal([0m, 1m, 1.5m, 2m, 3m, 4m], i.Options.Select(o => o.Value)));
        Assert.Equal("1+", mas.Items().First().Options.Single(o => o.Value == 1.5m).Display);

        // Only the muscle groups examined are graded.
        var result = OutcomeInstruments.Score(mas, [new("ELBOW-FLEX-R", 2m), new("ANKLE-PF-R", 1.5m)], null);
        Assert.Null(result.Total);
        Assert.Null(result.Band);
        Assert.Empty(result.Subscores);
    }

    [Fact]
    public void Ashworth_NeedsAGrade_AndOnlyItsOwnGrades()
    {
        var mas = OutcomeInstruments.MasInstrument;

        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(mas, [], null));
        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(mas, [new("ELBOW-FLEX-R", 2.5m)], null));
        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(mas, [new("ELBOW-FLEX-R", 2m, "X")], null));
        Assert.Throws<ArgumentException>(() => OutcomeInstruments.Score(mas, [new("NECK", 2m)], null));
    }

    [Fact]
    public void Ashworth_RecordsWithoutATotal_AndCannotBeACarePlanGoal()
    {
        var mas = OutcomeInstruments.MasInstrument;
        var measure = OutcomeMeasure.Record(
            Guid.NewGuid(), mas, OutcomeTimepoint.Admission, [new("KNEE-EXT-L", 3m)], Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Null(measure.Total);
        Assert.Null(measure.BandCode);
        Assert.Single(measure.Responses);

        var plan = CarePlan.Create(Guid.NewGuid(), "Spasticity", "Reduce tone", "Stretching", Guid.NewGuid());
        Assert.Throws<ArgumentException>(() => plan.SetOutcomeTarget(mas, 1m, null));
    }

    [Fact]
    public void Record_KeepsEveryAnswerAndTheScoredResult()
    {
        var berg = OutcomeInstruments.BergInstrument;
        var measure = OutcomeMeasure.Record(
            Guid.NewGuid(), berg, OutcomeTimepoint.Admission, All(berg, i => i.Code == "B01" ? 0 : 2), Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(26, measure.Total);
        Assert.Equal("MEDIUM-FALL-RISK", measure.BandCode);
        Assert.Equal(14, measure.Responses.Count);
        Assert.Equal(1, measure.InstrumentVersion);

        measure.MarkEnteredInError(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "Scored on the wrong patient");
        Assert.True(measure.IsEnteredInError);
        Assert.Throws<InvalidOperationException>(() =>
            measure.MarkEnteredInError(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "again"));
    }
}
