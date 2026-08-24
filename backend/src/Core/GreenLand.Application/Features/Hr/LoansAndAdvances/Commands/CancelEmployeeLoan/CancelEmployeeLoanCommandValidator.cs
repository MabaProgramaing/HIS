using FluentValidation;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.CancelEmployeeLoan;

public sealed class CancelEmployeeLoanCommandValidator : AbstractValidator<CancelEmployeeLoanCommand>
{
    public CancelEmployeeLoanCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
