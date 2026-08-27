using FluentValidation;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.ReassignWorkflowStep;

public sealed class ReassignWorkflowStepCommandValidator : AbstractValidator<ReassignWorkflowStepCommand>
{
    public ReassignWorkflowStepCommandValidator()
    {
        RuleFor(x => x.WorkflowStepInstanceId).NotEmpty();
        RuleFor(x => x.NewApproverEmployeeId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
