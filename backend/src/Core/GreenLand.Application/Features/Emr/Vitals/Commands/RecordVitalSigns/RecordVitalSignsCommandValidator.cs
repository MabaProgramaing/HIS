using FluentValidation;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.RecordVitalSigns;

/// <summary>
/// Bounds every numeric vital at the command boundary (HIS-225).
///
/// <para>
/// <b>What was wrong.</b> The command carries ten numeric fields and <b>exactly one was bounded —
/// <c>PainScore</c>, the one measurement that does not feed NEWS2.</b> The domain agreed: <c>VitalSigns.Create</c>
/// guards the three ids and <c>painScore is &lt; 0 or &gt; 10</c> and nothing else, so pain was bounded
/// <i>twice</i> and every early-warning parameter nowhere. This validator is the whole gate —
/// <c>VitalSigns.Create</c> is the sole construction site and no import or interop path writes vitals.
/// </para>
///
/// <para>
/// <b>Why it mattered more than tidiness.</b> <c>EarlyWarningCalculator</c> bands on ranges, so a mistyped
/// value goes one of two ways. Landing <i>inside</i> a band it <b>scores</b>: a respiratory rate of 18 typed as
/// 180, or a saturation of 95 typed as 9.5, both score maximum and raise a <b>false deterioration alarm</b>.
/// Landing outside every band the calculator degrades honestly into <c>unscored</c> — correct behaviour, and
/// why this is a validation change rather than a calculator one.
/// </para>
///
/// <para>
/// <b>And the same four measurements were already bounded in theatre</b>
/// (<c>SurgeryCommandValidators.cs:105-108</c>), one folder away — bounded when recorded during anaesthesia
/// and unbounded when recorded on the ward, which is the path that feeds the score. Those four numbers are
/// reused <b>verbatim</b>: a divergence between two validators over the same measurement in the same product
/// is worse than a bound that is loose by ten.
/// </para>
///
/// <para>
/// <b>These are typo bounds, not clinical ranges.</b> Every one is wide enough that no real patient is
/// refused; the target is an error of an order of magnitude, and a value that is merely unusual belongs in a
/// clinician's judgement rather than a 400. Each of the five that has no theatre twin is justified in the
/// HIS-225 LOG entry. All rules are conditional because every field is nullable and <b>a missing observation
/// is not an invalid one</b>.
/// </para>
/// </summary>
public sealed class RecordVitalSignsCommandValidator : AbstractValidator<RecordVitalSignsCommand>
{
    public RecordVitalSignsCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();

        // The four from SurgeryCommandValidators, unchanged.
        RuleFor(x => x.HeartRate).InclusiveBetween(0, 350).When(x => x.HeartRate is not null);
        RuleFor(x => x.SystolicBloodPressure).InclusiveBetween(0, 300).When(x => x.SystolicBloodPressure is not null);
        RuleFor(x => x.DiastolicBloodPressure).InclusiveBetween(0, 250).When(x => x.DiastolicBloodPressure is not null);
        RuleFor(x => x.OxygenSaturation).InclusiveBetween(0m, 100m).When(x => x.OxygenSaturation is not null);

        // The five with no theatre twin. See the LOG for each number's reasoning.
        RuleFor(x => x.TemperatureCelsius).InclusiveBetween(0m, 60m).When(x => x.TemperatureCelsius is not null);
        RuleFor(x => x.RespiratoryRate).InclusiveBetween(0, 120).When(x => x.RespiratoryRate is not null);
        RuleFor(x => x.WeightKg).InclusiveBetween(0m, 650m).When(x => x.WeightKg is not null);
        RuleFor(x => x.HeightCm).InclusiveBetween(0m, 300m).When(x => x.HeightCm is not null);
        RuleFor(x => x.BloodGlucose).InclusiveBetween(0m, 2000m).When(x => x.BloodGlucose is not null);

        RuleFor(x => x.PainScore).InclusiveBetween(0, 10).When(x => x.PainScore is not null);
        RuleFor(x => x.ConsciousnessScore).MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
