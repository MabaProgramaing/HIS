using FluentValidation;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.BeginPasskeyLogin;

public sealed class BeginPasskeyLoginCommandValidator : AbstractValidator<BeginPasskeyLoginCommand>
{
    public BeginPasskeyLoginCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty();
    }
}
