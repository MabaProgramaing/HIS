using FluentValidation;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.CreateBenefitPlan;

public sealed class CreateBenefitPlanCommandValidator : AbstractValidator<CreateBenefitPlanCommand>
{
    public CreateBenefitPlanCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.PlanType).IsInEnum();
        RuleFor(x => x.EmployerCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EmployeeCost).GreaterThanOrEqualTo(0);
    }
}
