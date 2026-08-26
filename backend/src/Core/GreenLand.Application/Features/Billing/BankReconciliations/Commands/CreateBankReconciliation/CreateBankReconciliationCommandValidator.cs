using FluentValidation;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.CreateBankReconciliation;

public sealed class CreateBankReconciliationCommandValidator : AbstractValidator<CreateBankReconciliationCommand>
{
    public CreateBankReconciliationCommandValidator()
    {
        RuleFor(x => x.BankAccountId).NotEmpty();
    }
}
