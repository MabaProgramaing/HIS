using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Templates.Commands.CreateWorkflowTemplate;

public sealed class CreateWorkflowTemplateCommandValidator : AbstractValidator<CreateWorkflowTemplateCommand>
{
    public CreateWorkflowTemplateCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(100)
            .Matches("^[a-zA-Z0-9_]+$").WithMessage("Code may only contain letters, digits and underscores.");
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.Locale).NotEmpty().MaximumLength(8);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.AllowedVariablesCsv).MaximumLength(1000);
    }
}
