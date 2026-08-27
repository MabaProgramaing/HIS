using FluentValidation;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.RecordExitInterview;

public sealed class RecordExitInterviewCommandValidator : AbstractValidator<RecordExitInterviewCommand>
{
    public RecordExitInterviewCommandValidator()
    {
        RuleFor(x => x.CaseId).NotEmpty();
        RuleFor(x => x.ManagerFeedback).MaximumLength(4000);
        RuleFor(x => x.WorkEnvironmentFeedback).MaximumLength(4000);
        RuleFor(x => x.CompensationFeedback).MaximumLength(4000);
        RuleFor(x => x.CareerFeedback).MaximumLength(4000);
        RuleFor(x => x.Notes).MaximumLength(4000);
    }
}
