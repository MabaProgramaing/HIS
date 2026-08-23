using FluentValidation;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyRegistration;

public sealed class CompletePasskeyRegistrationCommandValidator : AbstractValidator<CompletePasskeyRegistrationCommand>
{
    public CompletePasskeyRegistrationCommandValidator()
    {
        RuleFor(x => x.AttestationResponseJson).NotEmpty();
        RuleFor(x => x.Nickname).NotEmpty().MaximumLength(128);
    }
}
