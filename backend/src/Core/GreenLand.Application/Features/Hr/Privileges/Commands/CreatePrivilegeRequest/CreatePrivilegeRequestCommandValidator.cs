using FluentValidation;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.CreatePrivilegeRequest;

public sealed class CreatePrivilegeRequestCommandValidator : AbstractValidator<CreatePrivilegeRequestCommand>
{
    public CreatePrivilegeRequestCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ClinicalPrivilegeId).NotEmpty();
        RuleFor(x => x.PrivilegeType).IsInEnum();
        RuleFor(x => x.Justification).NotEmpty().MaximumLength(2000);
    }
}
