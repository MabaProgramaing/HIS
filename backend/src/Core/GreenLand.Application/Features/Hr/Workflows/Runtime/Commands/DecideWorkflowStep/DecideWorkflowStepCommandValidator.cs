using FluentValidation;

namespace GreenLand.Application.Features.Hr.Workflows.Runtime.Commands.DecideWorkflowStep;

public sealed class DecideWorkflowStepCommandValidator : AbstractValidator<DecideWorkflowStepCommand>
{
    public DecideWorkflowStepCommandValidator()
    {
        RuleFor(x => x.WorkflowInstanceId).NotEmpty();
        RuleFor(x => x.Decision).IsInEnum();
        RuleFor(x => x.Comments).MaximumLength(1000);
    }
}
