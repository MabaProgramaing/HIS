using FluentValidation;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyLogin;

public sealed class CompletePasskeyLoginCommandValidator : AbstractValidator<CompletePasskeyLoginCommand>
{
    public CompletePasskeyLoginCommandValidator()
    {
        RuleFor(x => x.ChallengeToken).NotEmpty();

        // Was .NotEmpty() alone (HIS-184). This route is [AllowAnonymous], so the body is whatever an
        // unauthenticated caller sends, and the handler and the WebAuthn service each parse it.
        this.AddAssertionResponseRules(x => x.AssertionResponseJson, nameof(CompletePasskeyLoginCommand.AssertionResponseJson));
    }
}
