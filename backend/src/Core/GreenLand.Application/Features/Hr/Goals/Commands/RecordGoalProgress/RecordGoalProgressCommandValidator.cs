using FluentValidation;

namespace GreenLand.Application.Features.Hr.Goals.Commands.RecordGoalProgress;

public sealed class RecordGoalProgressCommandValidator : AbstractValidator<RecordGoalProgressCommand>
{
    public RecordGoalProgressCommandValidator()
    {
        RuleFor(x => x.GoalId).NotEmpty();
        RuleFor(x => x.ProgressPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.UpdatedById).NotEmpty();
        RuleFor(x => x.Evidence).MaximumLength(2000);
    }
}
