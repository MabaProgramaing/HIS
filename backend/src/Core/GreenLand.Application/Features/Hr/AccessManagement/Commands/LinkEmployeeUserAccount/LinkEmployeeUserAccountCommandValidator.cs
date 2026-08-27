using FluentValidation;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.LinkEmployeeUserAccount;

public sealed class LinkEmployeeUserAccountCommandValidator : AbstractValidator<LinkEmployeeUserAccountCommand>
{
    public LinkEmployeeUserAccountCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
    }
}
