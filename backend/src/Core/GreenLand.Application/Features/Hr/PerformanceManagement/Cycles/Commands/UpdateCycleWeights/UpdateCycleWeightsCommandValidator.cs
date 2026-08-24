using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.UpdateCycleWeights;

public sealed class UpdateCycleWeightsCommandValidator : AbstractValidator<UpdateCycleWeightsCommand>
{
    public UpdateCycleWeightsCommandValidator()
    {
        RuleFor(x => x.GoalsWeight).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CompetenciesWeight).GreaterThanOrEqualTo(0);
        RuleFor(x => x.BehaviorWeight).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AttendanceWeight).GreaterThanOrEqualTo(0);
        RuleFor(x => x)
            .Must(x => x.GoalsWeight + x.CompetenciesWeight + x.BehaviorWeight + x.AttendanceWeight == 100m)
            .WithMessage("Component weights must add up to exactly 100.");
    }
}
