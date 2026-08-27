using FluentValidation;
using GreenLand.Domain.Entities.Workflow;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;

public sealed class DecideWorkflowTaskCommandValidator : AbstractValidator<DecideWorkflowTaskCommand>
{
    public DecideWorkflowTaskCommandValidator()
    {
        RuleFor(x => x.TaskId).NotEmpty();
        RuleFor(x => x.Decision)
            .Must(decision => decision is WorkflowDecision.Approved or WorkflowDecision.Rejected)
            .WithMessage("Decision must be Approved or Rejected.");
        RuleFor(x => x.Comment).MaximumLength(2000);
        RuleFor(x => x.Comment)
            .NotEmpty()
            .When(x => x.Decision == WorkflowDecision.Rejected)
            .WithMessage("A comment is mandatory when rejecting.");
    }
}
