using FluentValidation;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.RejectEmployeeLoan;

public sealed class RejectEmployeeLoanCommandValidator : AbstractValidator<RejectEmployeeLoanCommand>
{
    public RejectEmployeeLoanCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
