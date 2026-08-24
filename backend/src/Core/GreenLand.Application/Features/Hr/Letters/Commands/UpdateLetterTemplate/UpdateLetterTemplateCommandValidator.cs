using FluentValidation;

namespace GreenLand.Application.Features.Hr.Letters.Commands.UpdateLetterTemplate;

public sealed class UpdateLetterTemplateCommandValidator : AbstractValidator<UpdateLetterTemplateCommand>
{
    public UpdateLetterTemplateCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.LetterType).IsInEnum();
        RuleFor(x => x.BodyTemplate).NotEmpty().MaximumLength(16000);
    }
}
