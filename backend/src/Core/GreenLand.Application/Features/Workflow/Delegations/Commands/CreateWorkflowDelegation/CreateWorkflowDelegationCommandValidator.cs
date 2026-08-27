using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Delegations.Commands.CreateWorkflowDelegation;

public sealed class CreateWorkflowDelegationCommandValidator : AbstractValidator<CreateWorkflowDelegationCommand>
{
    public CreateWorkflowDelegationCommandValidator()
    {
        RuleFor(x => x.DelegateId).NotEmpty();
        RuleFor(x => x.EndsAt).GreaterThan(x => x.StartsAt)
            .WithMessage("The delegation window must end after it starts.");
        RuleFor(x => x.SourceModule).MaximumLength(50);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
