using FluentValidation;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.RecordVitalSigns;

public sealed class RecordVitalSignsCommandValidator : AbstractValidator<RecordVitalSignsCommand>
{
    public RecordVitalSignsCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.PainScore).InclusiveBetween(0, 10).When(x => x.PainScore is not null);
        RuleFor(x => x.ConsciousnessScore).MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
