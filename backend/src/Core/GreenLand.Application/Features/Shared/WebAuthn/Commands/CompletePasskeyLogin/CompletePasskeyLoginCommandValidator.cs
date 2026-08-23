using FluentValidation;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyLogin;

public sealed class CompletePasskeyLoginCommandValidator : AbstractValidator<CompletePasskeyLoginCommand>
{
    public CompletePasskeyLoginCommandValidator()
    {
        RuleFor(x => x.ChallengeToken).NotEmpty();
        RuleFor(x => x.AssertionResponseJson).NotEmpty();
    }
}
