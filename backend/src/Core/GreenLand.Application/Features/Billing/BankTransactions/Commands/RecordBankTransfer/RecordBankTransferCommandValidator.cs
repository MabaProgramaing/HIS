using FluentValidation;

namespace GreenLand.Application.Features.Billing.BankTransactions.Commands.RecordBankTransfer;

public sealed class RecordBankTransferCommandValidator : AbstractValidator<RecordBankTransferCommand>
{
    public RecordBankTransferCommandValidator()
    {
        RuleFor(x => x.FromBankAccountId).NotEmpty();
        RuleFor(x => x.ToBankAccountId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ReferenceNumber).MaximumLength(64);
        RuleFor(x => x).Must(x => x.FromBankAccountId != x.ToBankAccountId)
            .WithMessage("The source and destination bank accounts must be different.");
    }
}
