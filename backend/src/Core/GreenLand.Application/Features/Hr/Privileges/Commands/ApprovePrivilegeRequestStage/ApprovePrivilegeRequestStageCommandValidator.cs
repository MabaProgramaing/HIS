using FluentValidation;

namespace GreenLand.Application.Features.Hr.Privileges.Commands.ApprovePrivilegeRequestStage;

public sealed class ApprovePrivilegeRequestStageCommandValidator : AbstractValidator<ApprovePrivilegeRequestStageCommand>
{
    public ApprovePrivilegeRequestStageCommandValidator()
    {
        RuleFor(x => x.PrivilegeRequestId).NotEmpty();
        RuleFor(x => x.ApproverId).NotEmpty();
        RuleFor(x => x.Comments).MaximumLength(2000);
    }
}
