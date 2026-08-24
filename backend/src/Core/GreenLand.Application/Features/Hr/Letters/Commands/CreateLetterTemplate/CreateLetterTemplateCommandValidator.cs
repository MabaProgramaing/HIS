using FluentValidation;

namespace GreenLand.Application.Features.Hr.Letters.Commands.CreateLetterTemplate;

public sealed class CreateLetterTemplateCommandValidator : AbstractValidator<CreateLetterTemplateCommand>
{
    public CreateLetterTemplateCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.LetterType).IsInEnum();
        RuleFor(x => x.BodyTemplate).NotEmpty().MaximumLength(16000);
    }
}
