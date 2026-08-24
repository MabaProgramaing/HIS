using FluentValidation;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceEnrollment;

public sealed class CreateInsuranceEnrollmentCommandValidator : AbstractValidator<CreateInsuranceEnrollmentCommand>
{
    public CreateInsuranceEnrollmentCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.InsurancePlanId).NotEmpty();
        RuleFor(x => x.EmployeeContribution).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EmployerContribution).GreaterThanOrEqualTo(0);
    }
}
