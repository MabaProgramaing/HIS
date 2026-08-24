using FluentValidation;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.UpdateCredential;

public sealed class UpdateCredentialCommandValidator : AbstractValidator<UpdateCredentialCommand>
{
    public UpdateCredentialCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.CredentialNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IssuingAuthority).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ExpiryDate).GreaterThanOrEqualTo(x => x.IssueDate).When(x => x.ExpiryDate is not null && x.IssueDate is not null);
    }
}
