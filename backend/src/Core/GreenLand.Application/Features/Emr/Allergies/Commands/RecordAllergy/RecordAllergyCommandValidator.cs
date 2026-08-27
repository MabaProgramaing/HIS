using FluentValidation;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.RecordAllergy;

public sealed class RecordAllergyCommandValidator : AbstractValidator<RecordAllergyCommand>
{
    public RecordAllergyCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Allergen).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ReactionDescription).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Criticality).IsInEnum();
        RuleFor(x => x.VerificationStatus).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
