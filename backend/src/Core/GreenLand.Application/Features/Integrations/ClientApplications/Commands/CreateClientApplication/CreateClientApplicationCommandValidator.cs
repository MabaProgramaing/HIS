using FluentValidation;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;

public sealed class CreateClientApplicationCommandValidator : AbstractValidator<CreateClientApplicationCommand>
{
    public CreateClientApplicationCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Scopes).NotEmpty();
    }
}
