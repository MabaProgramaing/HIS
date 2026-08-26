using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.AddKnowledgeTransferTask;

public sealed class AddKnowledgeTransferTaskCommandValidator : AbstractValidator<AddKnowledgeTransferTaskCommand>
{
    public AddKnowledgeTransferTaskCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.DueDate).NotEmpty();
    }
}
