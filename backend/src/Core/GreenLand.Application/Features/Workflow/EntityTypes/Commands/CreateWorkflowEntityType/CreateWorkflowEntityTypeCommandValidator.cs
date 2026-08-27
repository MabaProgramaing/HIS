using FluentValidation;

namespace GreenLand.Application.Features.Workflow.EntityTypes.Commands.CreateWorkflowEntityType;

public sealed class CreateWorkflowEntityTypeCommandValidator : AbstractValidator<CreateWorkflowEntityTypeCommand>
{
    public CreateWorkflowEntityTypeCommandValidator()
    {
        RuleFor(x => x.SourceModule).NotEmpty().MaximumLength(50)
            .Matches("^[a-zA-Z]+$").WithMessage("Source module may only contain letters.");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100)
            .Matches("^[a-zA-Z0-9]+$").WithMessage("Code may only contain letters and digits.");
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(200);
    }
}
