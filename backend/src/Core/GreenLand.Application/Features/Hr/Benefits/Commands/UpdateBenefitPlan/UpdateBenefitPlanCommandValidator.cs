using FluentValidation;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.UpdateBenefitPlan;

public sealed class UpdateBenefitPlanCommandValidator : AbstractValidator<UpdateBenefitPlanCommand>
{
    public UpdateBenefitPlanCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.EmployerCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EmployeeCost).GreaterThanOrEqualTo(0);
    }
}
