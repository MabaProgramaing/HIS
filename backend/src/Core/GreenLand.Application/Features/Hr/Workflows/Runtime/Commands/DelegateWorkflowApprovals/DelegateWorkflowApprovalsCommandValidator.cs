using FluentValidation;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.DelegateWorkflowApprovals;

public sealed class DelegateWorkflowApprovalsCommandValidator : AbstractValidator<DelegateWorkflowApprovalsCommand>
{
    public DelegateWorkflowApprovalsCommandValidator()
    {
        RuleFor(x => x.DelegateEmployeeId).NotEmpty();
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
