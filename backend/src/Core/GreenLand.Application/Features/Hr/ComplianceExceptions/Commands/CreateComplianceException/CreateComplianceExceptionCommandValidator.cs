using FluentValidation;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Commands.CreateComplianceException;

public sealed class CreateComplianceExceptionCommandValidator : AbstractValidator<CreateComplianceExceptionCommand>
{
    public CreateComplianceExceptionCommandValidator()
    {
        RuleFor(x => x.Requirement).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ApproverEmployeeId).NotEmpty();
        RuleFor(x => x.RiskDescription).MaximumLength(2000);
        RuleFor(x => x.CompensatingControl).MaximumLength(2000);
        RuleFor(x => x.StartDate).NotEmpty();
        RuleFor(x => x.ExpirationDate).GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("Expiration date cannot be before the start date.");
    }
}
