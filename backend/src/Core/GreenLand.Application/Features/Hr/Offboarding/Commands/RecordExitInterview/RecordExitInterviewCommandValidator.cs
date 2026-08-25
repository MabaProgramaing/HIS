using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.RecordExitInterview;

public sealed class RecordExitInterviewCommandValidator : AbstractValidator<RecordExitInterviewCommand>
{
    public RecordExitInterviewCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.Notes).MaximumLength(4000);
    }
}
