using FluentValidation;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankDeposit;

public sealed class RecordBankDepositCommandValidator : AbstractValidator<RecordBankDepositCommand>
{
    public RecordBankDepositCommandValidator()
    {
        RuleFor(x => x.BankAccountId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.OffsetAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ReferenceNumber).MaximumLength(64);
    }
}
