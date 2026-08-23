using FluentValidation;

namespace GreenLand.Application.Features.Shared.Auth.Commands.DisableMfa;

public sealed class DisableMfaCommandValidator : AbstractValidator<DisableMfaCommand>
{
    public DisableMfaCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
    }
}
