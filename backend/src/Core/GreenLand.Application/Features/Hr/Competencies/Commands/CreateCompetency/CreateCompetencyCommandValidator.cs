using FluentValidation;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.CreateCompetency;

public sealed class CreateCompetencyCommandValidator : AbstractValidator<CreateCompetencyCommand>
{
    public CreateCompetencyCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Type).IsInEnum();
    }
}
