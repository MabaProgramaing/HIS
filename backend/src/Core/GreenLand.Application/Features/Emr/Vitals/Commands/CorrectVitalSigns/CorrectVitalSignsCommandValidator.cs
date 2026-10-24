using FluentValidation;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.CorrectVitalSigns;

/// <summary>
/// The same bounds as <c>RecordVitalSignsCommandValidator</c> (HIS-225).
///
/// <para>
/// <b>Both validators, or a correction accepts what a create refuses.</b> That asymmetry is the exact hole
/// <c>BusinessRuleJsonRules</c> was written to close for HIS-163, and a correction is at least as likely to
/// carry a typo as the original entry — somebody re-typing a figure they have just been told is wrong.
/// </para>
///
/// <para>
/// The ten rules are deliberately identical to the record validator's, including the four taken verbatim from
/// <c>SurgeryCommandValidators.cs:105-108</c>. See that validator's remarks for why these are typo bounds
/// rather than clinical ranges, and the HIS-225 LOG entry for each of the five numbers with no theatre twin.
/// </para>
/// </summary>
public sealed class CorrectVitalSignsCommandValidator : AbstractValidator<CorrectVitalSignsCommand>
{
    public CorrectVitalSignsCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty();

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

public sealed class MarkVitalSignsEnteredInErrorCommandValidator : AbstractValidator<MarkVitalSignsEnteredInErrorCommand>
{
    public MarkVitalSignsEnteredInErrorCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReasonItemId).NotEmpty();
    }
}
