using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteKnowledgeTransferTask;

public sealed class CompleteKnowledgeTransferTaskCommandValidator : AbstractValidator<CompleteKnowledgeTransferTaskCommand>
{
    public CompleteKnowledgeTransferTaskCommandValidator()
    {
        RuleFor(x => x.TaskId).NotEmpty();
    }
}
