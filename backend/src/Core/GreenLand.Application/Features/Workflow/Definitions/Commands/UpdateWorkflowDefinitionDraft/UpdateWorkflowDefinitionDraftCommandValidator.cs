using FluentValidation;

namespace GreenLand.Application.Features.Workflow.Definitions.Commands.UpdateWorkflowDefinitionDraft;

public sealed class UpdateWorkflowDefinitionDraftCommandValidator : AbstractValidator<UpdateWorkflowDefinitionDraftCommand>
{
    public UpdateWorkflowDefinitionDraftCommandValidator()
    {
        RuleFor(x => x.DefinitionId).NotEmpty();
        RuleFor(x => x.StepsJson).NotEmpty();
        RuleFor(x => x.ChangeReason).MaximumLength(500);
    }
}
