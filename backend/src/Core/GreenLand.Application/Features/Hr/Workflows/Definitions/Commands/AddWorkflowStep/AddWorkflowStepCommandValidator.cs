using FluentValidation;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.AddWorkflowStep;

public sealed class AddWorkflowStepCommandValidator : AbstractValidator<AddWorkflowStepCommand>
{
    public AddWorkflowStepCommandValidator()
    {
        RuleFor(x => x.WorkflowDefinitionId).NotEmpty();
        RuleFor(x => x.StepOrder).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.ApprovalMode).IsInEnum();
        RuleFor(x => x.MinApprovalsRequired).InclusiveBetween(1, 20);
        RuleFor(x => x.ApproverSourceType).IsInEnum();
        RuleFor(x => x.ApproverRoleCode).MaximumLength(100);
        RuleFor(x => x.SlaHours).GreaterThan(0).When(x => x.SlaHours is not null);
        RuleFor(x => x.ManagerHierarchyLevel).GreaterThan(0).When(x => x.ManagerHierarchyLevel is not null);
        RuleFor(x => x.ConditionEffect).IsInEnum();
    }
}
