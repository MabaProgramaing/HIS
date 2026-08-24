using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.CompleteCredentialVerification;

public sealed class CompleteCredentialVerificationCommandValidator : AbstractValidator<CompleteCredentialVerificationCommand>
{
    public CompleteCredentialVerificationCommandValidator()
    {
        RuleFor(x => x.CredentialVerificationId).NotEmpty();
        RuleFor(x => x.VerificationResult).IsInEnum().Must(r => r is PsvStatus.Verified or PsvStatus.Failed)
            .WithMessage("A verification can only be completed as Verified or Failed.");
        RuleFor(x => x.EvidenceNotes).MaximumLength(2000);
    }
}
