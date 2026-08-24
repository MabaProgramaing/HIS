using FluentValidation;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.UpdateInsurancePlan;

public sealed class UpdateInsurancePlanCommandValidator : AbstractValidator<UpdateInsurancePlanCommand>
{
    public UpdateInsurancePlanCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.DefaultEmployeeContribution).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DefaultEmployerContribution).GreaterThanOrEqualTo(0);
    }
}
