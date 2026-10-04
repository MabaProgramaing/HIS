using FluentValidation;

namespace GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyRegistration;

public sealed class CompletePasskeyRegistrationCommandValidator : AbstractValidator<CompletePasskeyRegistrationCommand>
{
    public CompletePasskeyRegistrationCommandValidator()
    {
        // The same two lines as the login validator carried, and the same fix (HIS-184). This command needs
        // a signed-in caller, which is why the task called it the milder twin -- but measured, it was the
        // worse of the two: its handler catches only InvalidOperationException, so a malformed body reached
        // the deserialize and threw JsonException straight past it.
        this.AddAttestationResponseRules(x => x.AttestationResponseJson, nameof(CompletePasskeyRegistrationCommand.AttestationResponseJson));

        RuleFor(x => x.Nickname).NotEmpty().MaximumLength(128);
    }
}
