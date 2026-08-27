using FluentValidation;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.UpdateAllergyClinicalDetails;

public sealed class UpdateAllergyClinicalDetailsCommandValidator : AbstractValidator<UpdateAllergyClinicalDetailsCommand>
{
    public UpdateAllergyClinicalDetailsCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReactionDescription).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Criticality).IsInEnum();
        RuleFor(x => x.VerificationStatus).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
