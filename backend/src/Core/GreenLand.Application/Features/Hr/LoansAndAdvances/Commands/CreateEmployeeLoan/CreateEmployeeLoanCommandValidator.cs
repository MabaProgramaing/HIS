using FluentValidation;

namespace GreenLand.Application.Features.Hr.LoansAndAdvances.Commands.CreateEmployeeLoan;

public sealed class CreateEmployeeLoanCommandValidator : AbstractValidator<CreateEmployeeLoanCommand>
{
    public CreateEmployeeLoanCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.LoanType).IsInEnum();
        RuleFor(x => x.Principal).GreaterThan(0);
        RuleFor(x => x.InterestRate).GreaterThanOrEqualTo(0).When(x => x.InterestRate is not null);
        RuleFor(x => x.NumberOfInstallments).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
