using FluentValidation;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.ChangeAllergyStatus;

public sealed class ChangeAllergyStatusCommandValidator : AbstractValidator<ChangeAllergyStatusCommand>
{
    public ChangeAllergyStatusCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
    }
}
