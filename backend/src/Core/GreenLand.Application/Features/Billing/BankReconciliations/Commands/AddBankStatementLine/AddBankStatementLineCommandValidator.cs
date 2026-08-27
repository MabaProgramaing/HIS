using FluentValidation;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Commands.AddBankStatementLine;

public sealed class AddBankStatementLineCommandValidator : AbstractValidator<AddBankStatementLineCommand>
{
    public AddBankStatementLineCommandValidator()
    {
        RuleFor(x => x.BankReconciliationId).NotEmpty();
        RuleFor(x => x.Amount).NotEqual(0m);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ReferenceNumber).MaximumLength(64);
    }
}
