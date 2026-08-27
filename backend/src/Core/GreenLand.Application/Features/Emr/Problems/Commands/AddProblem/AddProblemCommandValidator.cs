using FluentValidation;

namespace GreenLand.Application.Features.Emr.Problems.Commands.AddProblem;

public sealed class AddProblemCommandValidator : AbstractValidator<AddProblemCommand>
{
    public AddProblemCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().When(x => x.DiagnosisDefinitionId is null)
            .WithMessage("Either a diagnosis reference or a description is required.");
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Chronicity).IsInEnum();
        RuleFor(x => x.Certainty).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(2000);

        RuleFor(x => x.CodeSystem).NotEmpty().When(x => !string.IsNullOrWhiteSpace(x.Code) || !string.IsNullOrWhiteSpace(x.CodeDisplay))
            .WithMessage("A code system is required whenever a code is provided.");
        RuleFor(x => x.Code).NotEmpty().When(x => !string.IsNullOrWhiteSpace(x.CodeSystem))
            .WithMessage("A code is required whenever a code system is provided.");
        RuleFor(x => x.CodeDisplay).NotEmpty().When(x => !string.IsNullOrWhiteSpace(x.CodeSystem))
            .WithMessage("A display label is required whenever a code system is provided.");
    }
}
