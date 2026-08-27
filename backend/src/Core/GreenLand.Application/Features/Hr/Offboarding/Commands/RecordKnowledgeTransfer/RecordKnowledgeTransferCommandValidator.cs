using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.RecordKnowledgeTransfer;

public sealed class RecordKnowledgeTransferCommandValidator : AbstractValidator<RecordKnowledgeTransferCommand>
{
    public RecordKnowledgeTransferCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(4000);
    }
}
