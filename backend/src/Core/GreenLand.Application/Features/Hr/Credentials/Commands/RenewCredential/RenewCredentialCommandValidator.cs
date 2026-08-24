using FluentValidation;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.RenewCredential;

public sealed class RenewCredentialCommandValidator : AbstractValidator<RenewCredentialCommand>
{
    public RenewCredentialCommandValidator()
    {
        RuleFor(x => x.CredentialId).NotEmpty();
        RuleFor(x => x.CredentialNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IssuingAuthority).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ExpiryDate).GreaterThanOrEqualTo(x => x.IssueDate).When(x => x.ExpiryDate is not null && x.IssueDate is not null);
    }
}
