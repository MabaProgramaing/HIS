using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Definitions.Commands.CreateWorkflowDefinition;

public sealed class CreateWorkflowDefinitionCommandValidator : AbstractValidator<CreateWorkflowDefinitionCommand>
{
    public CreateWorkflowDefinitionCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100)
            .Matches("^[a-zA-Z0-9-]+$").WithMessage("Code may only contain letters, digits and dashes.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SourceModule).NotEmpty().MaximumLength(50);
        RuleFor(x => x.EntityType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.StepsJson).NotEmpty();
    }
}
