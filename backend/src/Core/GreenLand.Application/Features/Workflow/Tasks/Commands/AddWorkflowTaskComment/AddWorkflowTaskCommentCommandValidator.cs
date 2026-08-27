using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Tasks.Commands.AddWorkflowTaskComment;

public sealed class AddWorkflowTaskCommentCommandValidator : AbstractValidator<AddWorkflowTaskCommentCommand>
{
    public AddWorkflowTaskCommentCommandValidator()
    {
        RuleFor(x => x.TaskId).NotEmpty();
        RuleFor(x => x.Text).NotEmpty().MaximumLength(2000);
    }
}
