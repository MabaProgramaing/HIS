using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.AddPipObjective;

public sealed class AddPipObjectiveCommandValidator : AbstractValidator<AddPipObjectiveCommand>
{
    public AddPipObjectiveCommandValidator()
    {
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
    }
}
