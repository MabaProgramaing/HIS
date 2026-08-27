using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Instances.Commands.CancelWorkflowInstance;

public sealed class CancelWorkflowInstanceCommandValidator : AbstractValidator<CancelWorkflowInstanceCommand>
{
    public CancelWorkflowInstanceCommandValidator()
    {
        RuleFor(x => x.InstanceId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
