namespace GreenLand.Domain.Entities.Emr;

// The structured content of a physiotherapy assessment, schema version 1. Every coded value is an enum, a code
// from PhysiotherapyReference, or the id of an item in one of PhysiotherapyReference.Catalogs; free text is kept
// for narrative only (the complaint, the mechanism of injury, explanations behind a Yes, the summary, ICF
// entries and goals). A draft may be incomplete: every part is optional until the therapist fills it in.

public enum DurationUnit { Days = 1, Weeks = 2, Months = 3, Years = 4 }

public enum OnsetMode { Sudden = 1, Gradual = 2, Traumatic = 3 }

public enum ConditionCourse { Improving = 1, Stationary = 2, Deteriorating = 3 }

/// <summary>The body chart's views. Coordinates on a view are fractions of its width and height.</summary>
public enum BodyChartView { Anterior = 1, LateralRight = 2, LateralLeft = 3, Posterior = 4 }

public enum BloodPressureStatus { High = 1, Low = 2, Normal = 3 }

public enum DiabetesStatus { Type1 = 1, Type2 = 2, None = 3 }

public enum AlcoholUse { None = 1, Regular = 2, Occasional = 3 }

public enum MaritalStatus { Single = 1, Married = 2, Divorced = 3, Widowed = 4 }

public enum SocioeconomicStatus { Poor = 1, Fair = 2, Good = 3, Excellent = 4 }

public enum SkinTemperature { Normal = 1, Warm = 2, Cold = 3 }

public enum SwellingKind { None = 1, Pitting = 2, NonPitting = 3 }

public enum ScarKind { None = 1, Adherent = 2, NonAdherent = 3 }

public enum EndFeel { Normal = 1, Empty = 2, Hard = 3, Firm = 4, Soft = 5, Springy = 6, Spasm = 7 }

public enum BodySide { Right = 1, Left = 2 }

public enum SensationResult { Intact = 1, Impaired = 2, Absent = 3 }

public enum SpecialTestResult { Positive = 1, Negative = 2 }

public enum GaitPattern { Normal = 1, Antalgic = 2, Trendelenburg = 3, Hemiplegic = 4, Ataxic = 5, Steppage = 6, Scissoring = 7, Parkinsonian = 8 }

public enum IcfCategory { BodyFunction = 1, Activity = 2, Participation = 3, Environmental = 4, Personal = 5 }

public enum GoalTerm { Short = 1, Long = 2 }

public sealed record PhysioDuration(int Value, DurationUnit Unit);

public sealed record YesNoNote(bool? Answer, string? Note);

public sealed record PhysioSubjective(
    string? ChiefComplaint = null, PhysioDuration? Onset = null, OnsetMode? Mode = null, string? Mechanism = null, ConditionCourse? Condition = null);

/// <summary>
/// One pain: a circle on the body chart (centre and size as fractions of the view, so it scales with the drawing),
/// the region it falls in, and the SOCRATES properties recorded per pain. Radiation and associated symptoms are
/// recorded once for the whole assessment.
/// </summary>
public sealed record PainSite(
    BodyChartView View,
    decimal X,
    decimal Y,
    decimal Size,
    string RegionCode,
    PhysioDuration? Onset = null,
    IReadOnlyList<Guid>? CharacterIds = null,
    int? MorningNprs = null,
    int? ActivityNprs = null,
    int? NightNprs = null,
    IReadOnlyList<Guid>? AggravatingIds = null,
    IReadOnlyList<Guid>? EasingIds = null);

public sealed record PhysioPain(
    bool NotApplicable = false, IReadOnlyList<PainSite>? Sites = null, bool? Radiation = null, IReadOnlyList<Guid>? AssociatedSymptomIds = null);

public sealed record PhysioHistory(
    bool? Tuberculosis = null,
    bool? Asthma = null,
    BloodPressureStatus? BloodPressure = null,
    DiabetesStatus? Diabetes = null,
    YesNoNote? Cardiac = null,
    YesNoNote? PreviousInjuries = null,
    YesNoNote? Surgeries = null,
    YesNoNote? Hereditary = null,
    bool? Consanguinity = null,
    int? CigarettesPerDay = null,
    DateOnly? SmokingSince = null,
    AlcoholUse? Alcohol = null,
    DateOnly? AlcoholSince = null,
    Guid? OccupationId = null,
    string? Hobbies = null,
    int? HomeFloor = null,
    int? HomeStairs = null,
    MaritalStatus? MaritalStatus = null,
    int? Sons = null,
    int? Daughters = null,
    bool? FamilySupport = null,
    SocioeconomicStatus? Socioeconomic = null,
    string? FunctionalHistory = null);

/// <summary>A movement's range in degrees; side is null for a midline movement (cervical or lumbar flexion).</summary>
public sealed record RomEntry(string MovementCode, BodySide? Side, int? Active, int? Passive, EndFeel? EndFeel);

/// <summary>An Oxford grade, 0 to 5.</summary>
public sealed record MmtEntry(string MuscleCode, BodySide? Side, int Grade);

/// <summary>Deep tendon 0-4 (2 normal); superficial 0 absent / 1 present; pathological 0 negative / 1 positive.</summary>
public sealed record ReflexEntry(string ReflexCode, BodySide Side, int Grade);

public sealed record SpecialTestEntry(Guid TestId, BodySide? Side, SpecialTestResult Result);

public sealed record PhysioObjective(
    IReadOnlyList<Guid>? PostureFindingIds = null,
    IReadOnlyList<Guid>? SkinFindingIds = null,
    SkinTemperature? Temperature = null,
    bool? Tenderness = null,
    bool? Spasm = null,
    SwellingKind? Swelling = null,
    bool? Crepitus = null,
    ScarKind? Scar = null,
    bool? Adhesion = null,
    IReadOnlyList<RomEntry>? Rom = null,
    IReadOnlyList<MmtEntry>? Mmt = null,
    IReadOnlyList<ReflexEntry>? Reflexes = null,
    SensationResult? SuperficialSensation = null,
    SensationResult? DeepSensation = null,
    SensationResult? CombinedSensation = null,
    IReadOnlyList<SpecialTestEntry>? SpecialTests = null,
    GaitPattern? Gait = null,
    int? StepLengthCm = null,
    int? StrideLengthCm = null,
    decimal? TrueLengthRightCm = null,
    decimal? TrueLengthLeftCm = null,
    decimal? ApparentLengthRightCm = null,
    decimal? ApparentLengthLeftCm = null,
    string? Notes = null);

public sealed record IcfEntry(IcfCategory Category, string Text);

/// <summary>A goal; a measurable one is created as a care plan with an outcome target and linked here.</summary>
public sealed record PhysioGoal(string Text, GoalTerm Term, DateOnly? TargetDate = null, Guid? CarePlanId = null);

public sealed record HomeExercise(Guid ExerciseId, int? Sets = null, int? Reps = null, int? TimesPerDay = null);

public sealed record PhysioPlan(
    string? Summary = null,
    IReadOnlyList<IcfEntry>? Icf = null,
    IReadOnlyList<PhysioGoal>? Goals = null,
    IReadOnlyList<Guid>? InterventionIds = null,
    int? SessionsPerWeek = null,
    int? Weeks = null,
    IReadOnlyList<HomeExercise>? HomeProgramme = null);

public sealed record PhysiotherapyAssessmentContent(
    PhysioSubjective? Subjective = null,
    PhysioPain? Pain = null,
    PhysioHistory? History = null,
    PhysioObjective? Objective = null,
    PhysioPlan? Plan = null)
{
    public const int MaxNarrative = 2000;
    public const int MaxShortText = 300;
    public const int MaxPainSites = 12;
    public const int MaxRows = 60;

    /// <summary>
    /// What is wrong with the content against the fixed rules -- ranges, the fixed reference lists, lengths.
    /// Catalog ids are checked by the application, which can see the catalogs. Empty when it is valid.
    /// </summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        void Check(bool ok, string problem)
        {
            if (!ok)
                problems.Add(problem);
        }

        void Text(string? value, int max, string what) => Check(value is null || value.Length <= max, $"{what} is at most {max} characters.");
        void Count(int? value, int min, int max, string what) => Check(value is null || (value >= min && value <= max), $"{what} is between {min} and {max}.");
        void Duration(PhysioDuration? value, string what) =>
            Check(value is null || (value.Value is >= 0 and <= 1000 && Enum.IsDefined(value.Unit)), $"{what} is a duration of 0 to 1000 days, weeks, months or years.");

        if (Subjective is { } s)
        {
            Text(s.ChiefComplaint, MaxNarrative, "The chief complaint");
            Text(s.Mechanism, MaxNarrative, "The mechanism of injury");
            Duration(s.Onset, "The onset");
        }

        if (Pain is { } pain)
        {
            var sites = pain.Sites ?? [];
            Check(!pain.NotApplicable || (sites.Count == 0 && pain.Radiation is null && (pain.AssociatedSymptomIds?.Count ?? 0) == 0),
                "A pain assessment marked not applicable records no pain.");
            Check(sites.Count <= MaxPainSites, $"At most {MaxPainSites} pain sites.");
            foreach (var site in sites)
            {
                Check(Enum.IsDefined(site.View), "A pain site is on one of the body chart's views.");
                Check(site.X is >= 0 and <= 1 && site.Y is >= 0 and <= 1, "A pain site lies on the body chart.");
                Check(site.Size is > 0 and <= 0.2m, "A pain site's size is more than 0 and at most a fifth of the drawing.");
                Check(PhysiotherapyReference.IsRegion(site.RegionCode), $"'{site.RegionCode}' is not a body region.");
                Duration(site.Onset, "A pain's onset");
                Count(site.MorningNprs, 0, 10, "Pain in the morning (NPRS)");
                Count(site.ActivityNprs, 0, 10, "Pain during activity (NPRS)");
                Count(site.NightNprs, 0, 10, "Pain at night (NPRS)");
            }
        }

        if (History is { } h)
        {
            foreach (var (note, what) in new[] { (h.Cardiac, "Cardiac problems"), (h.PreviousInjuries, "Previous injuries"), (h.Surgeries, "Surgeries"), (h.Hereditary, "Hereditary disease") })
            {
                Text(note?.Note, MaxShortText, what);
                Check(note?.Note is null || note.Answer == true, $"{what} carries an explanation only behind a Yes.");
            }

            Count(h.CigarettesPerDay, 0, 200, "Cigarettes a day");
            Count(h.HomeFloor, 0, 100, "The floor");
            Count(h.HomeStairs, 0, 1000, "The stairs");
            Count(h.Sons, 0, 30, "Sons");
            Count(h.Daughters, 0, 30, "Daughters");
            Text(h.Hobbies, MaxShortText, "Hobbies");
            Text(h.FunctionalHistory, MaxNarrative, "The functional history");
        }

        if (Objective is { } o)
        {
            Check((o.Rom?.Count ?? 0) <= MaxRows && (o.Mmt?.Count ?? 0) <= MaxRows && (o.Reflexes?.Count ?? 0) <= MaxRows
                && (o.SpecialTests?.Count ?? 0) <= MaxRows, $"At most {MaxRows} rows in a table.");

            foreach (var row in o.Rom ?? [])
            {
                var movement = PhysiotherapyReference.FindMovement(row.MovementCode);
                Check(movement is not null, $"'{row.MovementCode}' is not a measured movement.");
                Check(movement is null || (row.Side is not null) == movement.Bilateral, $"{movement?.NameEn} is measured {(movement?.Bilateral == true ? "per side" : "once")}.");
                Count(row.Active, -30, 360, "An active range");
                Count(row.Passive, -30, 360, "A passive range");
            }

            foreach (var row in o.Mmt ?? [])
            {
                var muscle = PhysiotherapyReference.FindMuscle(row.MuscleCode);
                Check(muscle is not null, $"'{row.MuscleCode}' is not a tested muscle group.");
                Check(muscle is null || (row.Side is not null) == muscle.Bilateral, $"{muscle?.NameEn} is tested {(muscle?.Bilateral == true ? "per side" : "once")}.");
                Count(row.Grade, 0, 5, "An Oxford grade");
            }

            foreach (var row in o.Reflexes ?? [])
            {
                var reflex = PhysiotherapyReference.FindReflex(row.ReflexCode);
                Check(reflex is not null, $"'{row.ReflexCode}' is not a tested reflex.");
                Count(row.Grade, 0, reflex?.Kind == ReflexKind.DeepTendon ? 4 : 1, $"The {reflex?.NameEn} grade");
            }

            Count(o.StepLengthCm, 0, 300, "The step length");
            Count(o.StrideLengthCm, 0, 400, "The stride length");
            foreach (var length in new[] { o.TrueLengthRightCm, o.TrueLengthLeftCm, o.ApparentLengthRightCm, o.ApparentLengthLeftCm })
                Check(length is null or (> 0 and < 200), "A limb length is between 0 and 200 cm.");
            Text(o.Notes, MaxNarrative, "The objective notes");
        }

        if (Plan is { } p)
        {
            Text(p.Summary, MaxNarrative, "The summary");
            foreach (var entry in p.Icf ?? [])
            {
                Check(!string.IsNullOrWhiteSpace(entry.Text), "An ICF entry says something.");
                Text(entry.Text, MaxShortText, "An ICF entry");
            }

            foreach (var goal in p.Goals ?? [])
            {
                Check(!string.IsNullOrWhiteSpace(goal.Text), "A goal says something.");
                Text(goal.Text, MaxShortText, "A goal");
            }

            Count(p.SessionsPerWeek, 1, 14, "Sessions a week");
            Count(p.Weeks, 1, 104, "The number of weeks");
            foreach (var exercise in p.HomeProgramme ?? [])
            {
                Count(exercise.Sets, 1, 20, "Sets");
                Count(exercise.Reps, 1, 200, "Repetitions");
                Count(exercise.TimesPerDay, 1, 10, "Times a day");
            }
        }

        return problems;
    }

    /// <summary>Every reference-catalog id the content uses, with the catalog it must come from.</summary>
    public IEnumerable<(string Catalog, Guid Id)> CatalogReferences()
    {
        foreach (var site in Pain?.Sites ?? [])
        {
            foreach (var id in site.CharacterIds ?? []) yield return (PhysiotherapyReference.Catalogs.PainCharacter, id);
            foreach (var id in site.AggravatingIds ?? []) yield return (PhysiotherapyReference.Catalogs.PainAggravating, id);
            foreach (var id in site.EasingIds ?? []) yield return (PhysiotherapyReference.Catalogs.PainEasing, id);
        }

        foreach (var id in Pain?.AssociatedSymptomIds ?? []) yield return (PhysiotherapyReference.Catalogs.PainAssociatedSymptom, id);
        if (History?.OccupationId is { } occupation) yield return (PhysiotherapyReference.Catalogs.Occupation, occupation);
        foreach (var id in Objective?.PostureFindingIds ?? []) yield return (PhysiotherapyReference.Catalogs.PostureFinding, id);
        foreach (var id in Objective?.SkinFindingIds ?? []) yield return (PhysiotherapyReference.Catalogs.SkinFinding, id);
        foreach (var test in Objective?.SpecialTests ?? []) yield return (PhysiotherapyReference.Catalogs.SpecialTest, test.TestId);
        foreach (var id in Plan?.InterventionIds ?? []) yield return (PhysiotherapyReference.Catalogs.Intervention, id);
        foreach (var exercise in Plan?.HomeProgramme ?? []) yield return (PhysiotherapyReference.Catalogs.HomeExercise, exercise.ExerciseId);
    }
}
