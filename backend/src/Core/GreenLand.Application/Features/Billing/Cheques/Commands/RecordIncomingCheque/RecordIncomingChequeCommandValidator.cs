using FluentValidation;

namespace GreenLand.Application.Features.Billing.Cheques.Commands.RecordIncomingCheque;

public sealed class RecordIncomingChequeCommandValidator : AbstractValidator<RecordIncomingChequeCommand>
{
    public RecordIncomingChequeCommandValidator()
    {
        RuleFor(x => x.ChequeNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.BankAccountId).NotEmpty();
        RuleFor(x => x.PayerName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.OffsetAccountId).NotEmpty();
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.DueDate).GreaterThanOrEqualTo(x => x.ReceivedDate).When(x => x.DueDate is not null);
    }
}
