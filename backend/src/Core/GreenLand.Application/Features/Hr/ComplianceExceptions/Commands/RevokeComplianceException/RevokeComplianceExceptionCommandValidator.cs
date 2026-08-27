using FluentValidation;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Commands.RevokeComplianceException;

public sealed class RevokeComplianceExceptionCommandValidator : AbstractValidator<RevokeComplianceExceptionCommand>
{
    public RevokeComplianceExceptionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
