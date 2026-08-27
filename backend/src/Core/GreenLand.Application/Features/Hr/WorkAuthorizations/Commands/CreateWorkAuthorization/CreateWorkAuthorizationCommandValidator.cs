using FluentValidation;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Commands.CreateWorkAuthorization;

public sealed class CreateWorkAuthorizationCommandValidator : AbstractValidator<CreateWorkAuthorizationCommand>
{
    public CreateWorkAuthorizationCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.AuthorizationType).IsInEnum();
        RuleFor(x => x.DocumentNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.IssuingAuthority).NotEmpty().MaximumLength(300);
        RuleFor(x => x.SponsorName).MaximumLength(300);
        RuleFor(x => x.ExpirationDate).GreaterThanOrEqualTo(x => x.IssueDate).When(x => x.ExpirationDate is not null && x.IssueDate is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
