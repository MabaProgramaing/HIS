using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.CompleteWorkflowTask;

public sealed class CompleteWorkflowTaskCommandValidator : AbstractValidator<CompleteWorkflowTaskCommand>
{
    public CompleteWorkflowTaskCommandValidator()
    {
        RuleFor(x => x.TaskId).NotEmpty();
        RuleFor(x => x.Comment).MaximumLength(2000);
    }
}
