using FluentValidation;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Commands.UpdateClientApplication;

public sealed class UpdateClientApplicationCommandValidator : AbstractValidator<UpdateClientApplicationCommand>
{
    public UpdateClientApplicationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Scopes).NotEmpty();
    }
}
