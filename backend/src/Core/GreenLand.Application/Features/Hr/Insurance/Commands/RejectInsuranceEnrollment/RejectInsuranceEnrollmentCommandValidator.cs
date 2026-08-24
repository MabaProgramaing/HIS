using FluentValidation;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.RejectInsuranceEnrollment;

public sealed class RejectInsuranceEnrollmentCommandValidator : AbstractValidator<RejectInsuranceEnrollmentCommand>
{
    public RejectInsuranceEnrollmentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
