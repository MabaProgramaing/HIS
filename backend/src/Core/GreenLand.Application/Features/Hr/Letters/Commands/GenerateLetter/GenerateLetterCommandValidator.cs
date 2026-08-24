using FluentValidation;

namespace GreenLand.Application.Features.Hr.Letters.Commands.GenerateLetter;

public sealed class GenerateLetterCommandValidator : AbstractValidator<GenerateLetterCommand>
{
    public GenerateLetterCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.TemplateId).NotEmpty();
    }
}
