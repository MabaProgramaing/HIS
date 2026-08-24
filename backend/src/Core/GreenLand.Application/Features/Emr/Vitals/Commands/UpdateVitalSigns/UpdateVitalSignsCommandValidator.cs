using FluentValidation;

namespace GreenLand.Application.Features.Emr.Vitals.Commands.UpdateVitalSigns;

public sealed class UpdateVitalSignsCommandValidator : AbstractValidator<UpdateVitalSignsCommand>
{
    public UpdateVitalSignsCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.PainScore).InclusiveBetween(0, 10).When(x => x.PainScore is not null);
        RuleFor(x => x.ConsciousnessScore).MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
