using FluentValidation;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.EnrollBenefit;

public sealed class EnrollBenefitCommandValidator : AbstractValidator<EnrollBenefitCommand>
{
    public EnrollBenefitCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.BenefitPlanId).NotEmpty();
        RuleFor(x => x.EmployerCostOverride).GreaterThanOrEqualTo(0).When(x => x.EmployerCostOverride is not null);
        RuleFor(x => x.EmployeeCostOverride).GreaterThanOrEqualTo(0).When(x => x.EmployeeCostOverride is not null);
    }
}
