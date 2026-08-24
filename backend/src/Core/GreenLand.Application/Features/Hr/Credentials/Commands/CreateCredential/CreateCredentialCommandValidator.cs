using FluentValidation;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.CreateCredential;

public sealed class CreateCredentialCommandValidator : AbstractValidator<CreateCredentialCommand>
{
    public CreateCredentialCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.CredentialNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IssuingAuthority).NotEmpty().MaximumLength(300);
        RuleFor(x => x.ExpiryDate).GreaterThanOrEqualTo(x => x.IssueDate).When(x => x.ExpiryDate is not null && x.IssueDate is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.Restrictions).MaximumLength(2000);
    }
}
