using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Cycles.Commands.CreateCycle;

public sealed class CreateCycleCommandValidator : AbstractValidator<CreateCycleCommand>
{
    public CreateCycleCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate);
        RuleFor(x => x.GoalsWeight).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CompetenciesWeight).GreaterThanOrEqualTo(0);
        RuleFor(x => x.BehaviorWeight).GreaterThanOrEqualTo(0);
        RuleFor(x => x.AttendanceWeight).GreaterThanOrEqualTo(0);
        RuleFor(x => x)
            .Must(x => x.GoalsWeight + x.CompetenciesWeight + x.BehaviorWeight + x.AttendanceWeight == 100m)
            .WithMessage("Component weights must add up to exactly 100.");
    }
}
