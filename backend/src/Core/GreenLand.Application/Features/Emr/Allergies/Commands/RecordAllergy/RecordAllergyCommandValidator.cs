using FluentValidation;

namespace GreenLand.Application.Features.Emr.Allergies.Commands.RecordAllergy;

public sealed class RecordAllergyCommandValidator : AbstractValidator<RecordAllergyCommand>
{
    public RecordAllergyCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        // Structured entry (policy §27): the catalog reference is the primary path; a bare string
        // remains accepted only for legacy/API callers until every entry point is migrated.
        RuleFor(x => x.Allergen).NotEmpty().MaximumLength(300).When(x => x.AllergenItemId is null)
            .WithMessage("Either an allergen reference or an allergen name is required.");
        RuleFor(x => x.Allergen).MaximumLength(300);
        RuleFor(x => x.ReactionDescription).NotEmpty().MaximumLength(1000).When(x => x.ReactionItemId is null)
            .WithMessage("Either a reaction reference or a reaction description is required.");
        RuleFor(x => x.ReactionDescription).MaximumLength(1000);
        RuleFor(x => x.Severity).IsInEnum();
        RuleFor(x => x.Criticality).IsInEnum();
        RuleFor(x => x.VerificationStatus).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
