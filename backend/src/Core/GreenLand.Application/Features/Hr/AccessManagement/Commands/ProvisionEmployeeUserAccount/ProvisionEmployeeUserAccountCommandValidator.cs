using FluentValidation;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.ProvisionEmployeeUserAccount;

public sealed class ProvisionEmployeeUserAccountCommandValidator : AbstractValidator<ProvisionEmployeeUserAccountCommand>
{
    public ProvisionEmployeeUserAccountCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Username).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
    }
}
