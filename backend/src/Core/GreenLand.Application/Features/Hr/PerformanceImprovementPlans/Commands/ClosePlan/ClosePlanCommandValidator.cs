using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.ClosePlan;

public sealed class ClosePlanCommandValidator : AbstractValidator<ClosePlanCommand>
{
    public ClosePlanCommandValidator()
    {
        RuleFor(x => x.ClosureNotes).MaximumLength(2000);
    }
}
