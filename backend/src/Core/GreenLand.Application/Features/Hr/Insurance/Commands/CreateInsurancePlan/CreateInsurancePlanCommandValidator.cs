using FluentValidation;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsurancePlan;

public sealed class CreateInsurancePlanCommandValidator : AbstractValidator<CreateInsurancePlanCommand>
{
    public CreateInsurancePlanCommandValidator()
    {
        RuleFor(x => x.InsuranceProviderId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.CoverageType).IsInEnum();
        RuleFor(x => x.DefaultEmployeeContribution).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DefaultEmployerContribution).GreaterThanOrEqualTo(0);
    }
}
