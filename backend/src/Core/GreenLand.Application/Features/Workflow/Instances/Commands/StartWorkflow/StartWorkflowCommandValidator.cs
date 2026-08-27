using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Instances.Commands.StartWorkflow;

public sealed class StartWorkflowCommandValidator : AbstractValidator<StartWorkflowCommand>
{
    public StartWorkflowCommandValidator()
    {
        RuleFor(x => x.DefinitionCode).NotEmpty().MaximumLength(100);
        RuleFor(x => x.SourceEntityId).NotEmpty().MaximumLength(100);
        RuleFor(x => x.BusinessKey).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Context)
            .Must(context => context!.Values.All(v => v is null || v.Length <= 1000))
            .When(x => x.Context is not null)
            .WithMessage("Context values may not exceed 1000 characters.");
    }
}
