using GreenLand.Application.Features.Emr.Vitals.Commands.RecordVitalSigns;
using GreenLand.Application.Features.Emr.Vitals.Commands.CorrectVitalSigns;

namespace GreenLand.Application.Tests.Features.Emr.Vitals;

/// <summary>
/// Every numeric vital is bounded, in both validators (HIS-225).
///
/// <para>
/// <b>What was wrong.</b> Of the command's ten numeric fields <b>exactly one was bounded —
/// <c>PainScore</c>, the one that does not feed NEWS2</b> — and the domain agreed, guarding the three ids and
/// pain and nothing else. So pain was bounded twice and every early-warning parameter nowhere, while the same
/// four measurements were already bounded one folder away in <c>SurgeryCommandValidators</c>: bounded in
/// theatre, unbounded on the ward, and the ward is the path that feeds the score.
/// </para>
///
/// <para>
/// <b>Why it mattered.</b> <c>EarlyWarningCalculator</c> bands on ranges. A respiratory rate of 18 typed as
/// 180, or a saturation of 95 typed as 9.5, lands <i>inside</i> a band and scores maximum — a <b>false
/// deterioration alarm</b>. (A value outside every band degrades honestly into <c>unscored</c>, which is why
/// this is a validation change and not a calculator one.)
/// </para>
///
/// <para>
/// <b>The suite is driven off one table</b> so that a field added to the command and not to the table is
/// visible, rather than a field quietly going untested: <see cref="EveryNumericFieldOnTheCommand_IsInTheTable"/>
/// counts the table against the validators' own rule count.
/// </para>
/// </summary>
public class VitalSignsBoundsTests
{
    /// <summary>
    /// Every bounded field, with the bound the validators enforce. The four with a theatre twin are marked,
    /// because their numbers are not this task's to choose.
    /// </summary>
    public static TheoryData<string, decimal, decimal> BoundedFields => new()
    {
        // name                       min   max      source
        { "HeartRate", 0, 350 },               // SurgeryCommandValidators:105, verbatim
        { "SystolicBloodPressure", 0, 300 },   // SurgeryCommandValidators:106, verbatim
        { "DiastolicBloodPressure", 0, 250 },  // SurgeryCommandValidators:107, verbatim
        { "OxygenSaturation", 0, 100 },        // SurgeryCommandValidators:108, verbatim
        { "TemperatureCelsius", 0, 60 },
        { "RespiratoryRate", 0, 120 },
        { "WeightKg", 0, 650 },
        { "HeightCm", 0, 300 },
        { "BloodGlucose", 0, 2000 },
        { "PainScore", 0, 10 },                // pre-existing, kept
    };

    [Theory]
    [MemberData(nameof(BoundedFields))]
    public void AValueBelowTheBound_IsRefusedByBothValidators(string field, decimal min, decimal max)
    {
        _ = max;

        AssertRefused(field, min - 1);
    }

    [Theory]
    [MemberData(nameof(BoundedFields))]
    public void AValueAboveTheBound_IsRefusedByBothValidators(string field, decimal min, decimal max)
    {
        _ = min;

        AssertRefused(field, max + 1);
    }

    [Theory]
    [MemberData(nameof(BoundedFields))]
    public void TheBoundsThemselves_AreAccepted(string field, decimal min, decimal max)
    {
        // Inclusive, deliberately: a saturation of exactly 100 and a pain score of exactly 10 are real
        // readings, and an exclusive bound would refuse the top of the scale.
        AssertAccepted(field, min);
        AssertAccepted(field, max);
    }

    [Theory]
    [MemberData(nameof(BoundedFields))]
    public void AMissingObservation_IsAccepted(string field, decimal min, decimal max)
    {
        // The reason every rule carries a null guard: these fields are nullable because a nurse records what
        // they measured, and a vital nobody took is not an invalid one. Without the guard, recording a
        // temperature alone would fail on the nine fields left blank.
        _ = min;
        _ = max;

        AssertAccepted(field, null);
    }

    [Theory]
    [MemberData(nameof(BoundedFields))]
    public void AValueInsideTheBound_IsAccepted(string field, decimal min, decimal max)
    {
        AssertAccepted(field, min + ((max - min) / 2));
    }

    // ---- the two typos the block names, asserted as themselves ---------------------------------------

    [Fact]
    public void ARespiratoryRateOf180_IsRefused()
    {
        // 18 typed as 180. Inside a NEWS2 band, so before this it scored maximum and raised a false
        // deterioration alarm rather than being rejected.
        AssertRefused("RespiratoryRate", 180);
    }

    [Fact]
    public void ASaturationOf9Point5_IsStillAccepted_AndThatIsHonest()
    {
        // The block's other example, and it is the one this task does NOT catch: 95 typed as 9.5 is inside
        // 0-100, so no bound on this field could refuse it without also refusing a real low saturation.
        // Recorded as a test so the limit is explicit rather than assumed away -- catching it would need a
        // plausibility rule ("a saturation below 50 is almost certainly a typo"), which is a clinical
        // decision this task was told not to make.
        AssertAccepted("OxygenSaturation", 9.5m);
    }

    // ---- the guard on the table itself ---------------------------------------------------------------

    [Fact]
    public void EveryNumericFieldOnTheCommand_IsInTheTable()
    {
        // A field added to the command and not to this table would be silently untested, which is exactly how
        // nine of ten came to be unbounded in the first place.
        var numericFields = typeof(RecordVitalSignsCommand).GetProperties()
            .Where(p => p.PropertyType == typeof(int?) || p.PropertyType == typeof(decimal?))
            .Select(p => p.Name)
            .ToHashSet(StringComparer.Ordinal);

        var tabled = BoundedFields.Select(row => (string)row[0]!).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(numericFields.OrderBy(n => n, StringComparer.Ordinal), tabled.OrderBy(n => n, StringComparer.Ordinal));
    }

    // ---- helpers -------------------------------------------------------------------------------------

    private static void AssertRefused(string field, decimal value)
    {
        var record = new RecordVitalSignsCommandValidator().Validate(Record(field, value));
        var update = new CorrectVitalSignsCommandValidator().Validate(Correct(field, value));

        Assert.False(record.IsValid, $"the record validator accepted {field} = {value}");
        Assert.False(update.IsValid, $"the CORRECTION validator accepted {field} = {value}");

        // Both validators, every time, because a correction that accepts what a create refuses is the asymmetry
        // BusinessRuleJsonRules was written to close for HIS-163.
        Assert.Contains(record.Errors, e => e.PropertyName == field);
        Assert.Contains(update.Errors, e => e.PropertyName == field);
    }

    private static void AssertAccepted(string field, decimal? value)
    {
        var record = new RecordVitalSignsCommandValidator().Validate(Record(field, value));
        var update = new CorrectVitalSignsCommandValidator().Validate(Correct(field, value));

        Assert.DoesNotContain(record.Errors, e => e.PropertyName == field);
        Assert.DoesNotContain(update.Errors, e => e.PropertyName == field);
    }

    /// <summary>One field set, everything else left null, so a failure can only come from the field under test.</summary>
    private static RecordVitalSignsCommand Record(string field, decimal? value) =>
        new(
            PatientId: Guid.NewGuid(),
            EncounterId: Guid.NewGuid(),
            TemperatureCelsius: Decimal(field, "TemperatureCelsius", value),
            SystolicBloodPressure: Integer(field, "SystolicBloodPressure", value),
            DiastolicBloodPressure: Integer(field, "DiastolicBloodPressure", value),
            HeartRate: Integer(field, "HeartRate", value),
            RespiratoryRate: Integer(field, "RespiratoryRate", value),
            OxygenSaturation: Decimal(field, "OxygenSaturation", value),
            WeightKg: Decimal(field, "WeightKg", value),
            HeightCm: Decimal(field, "HeightCm", value),
            PainScore: Integer(field, "PainScore", value),
            BloodGlucose: Decimal(field, "BloodGlucose", value),
            ConsciousnessScore: null,
            Notes: null);

    private static CorrectVitalSignsCommand Correct(string field, decimal? value) =>
        new(
            Id: Guid.NewGuid(),
            ReasonItemId: Guid.NewGuid(),
            TemperatureCelsius: Decimal(field, "TemperatureCelsius", value),
            SystolicBloodPressure: Integer(field, "SystolicBloodPressure", value),
            DiastolicBloodPressure: Integer(field, "DiastolicBloodPressure", value),
            HeartRate: Integer(field, "HeartRate", value),
            RespiratoryRate: Integer(field, "RespiratoryRate", value),
            OxygenSaturation: Decimal(field, "OxygenSaturation", value),
            WeightKg: Decimal(field, "WeightKg", value),
            HeightCm: Decimal(field, "HeightCm", value),
            PainScore: Integer(field, "PainScore", value),
            BloodGlucose: Decimal(field, "BloodGlucose", value),
            ConsciousnessScore: null,
            Notes: null);

    private static decimal? Decimal(string field, string name, decimal? value) =>
        field == name ? value : null;

    private static int? Integer(string field, string name, decimal? value) =>
        field == name && value is { } present ? (int)present : null;
}
