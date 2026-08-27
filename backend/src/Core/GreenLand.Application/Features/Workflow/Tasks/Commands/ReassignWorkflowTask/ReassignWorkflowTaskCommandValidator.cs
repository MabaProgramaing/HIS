using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.ReassignWorkflowTask;

public sealed class ReassignWorkflowTaskCommandValidator : AbstractValidator<ReassignWorkflowTaskCommand>
{
    public ReassignWorkflowTaskCommandValidator()
    {
        RuleFor(x => x.TaskId).NotEmpty();
        RuleFor(x => x.NewAssigneeId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
