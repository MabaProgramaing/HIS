using FluentValidation;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.CreateClinicalPrivilege;

public sealed class CreateClinicalPrivilegeCommandValidator : AbstractValidator<CreateClinicalPrivilegeCommand>
{
    public CreateClinicalPrivilegeCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
    }
}
