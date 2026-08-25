using FluentValidation;

namespace GreenLand.Application.Features.Hr.PerformanceImprovementPlans.Commands.CreatePlan;

public sealed class CreatePlanCommandValidator : AbstractValidator<CreatePlanCommand>
{
    public CreatePlanCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ManagerId).NotEmpty();
        RuleFor(x => x.Issue).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ExpectedImprovement).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.SupportProvided).MaximumLength(2000);
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate);
    }
}
