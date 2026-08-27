using FluentValidation;

namespace GreenLand.Application.Features.Hr.Letters.Commands.AcknowledgeGeneratedLetter;

public sealed class AcknowledgeGeneratedLetterCommandValidator : AbstractValidator<AcknowledgeGeneratedLetterCommand>
{
    public AcknowledgeGeneratedLetterCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.SignedBy).NotEmpty().MaximumLength(256);
    }
}
