using FluentValidation;

namespace GreenLand.Application.Features.Hr.Workflows.Definitions.Commands.CreateWorkflowDefinition;

public sealed class CreateWorkflowDefinitionCommandValidator : AbstractValidator<CreateWorkflowDefinitionCommand>
{
    public CreateWorkflowDefinitionCommandValidator()
    {
        RuleFor(x => x.Key).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.EntityType).NotEmpty().MaximumLength(100);
    }
}
