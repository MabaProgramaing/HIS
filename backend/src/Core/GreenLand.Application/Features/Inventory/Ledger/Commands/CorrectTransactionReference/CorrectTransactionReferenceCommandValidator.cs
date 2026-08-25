using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.CorrectTransactionReference;

public sealed class CorrectTransactionReferenceCommandValidator : AbstractValidator<CorrectTransactionReferenceCommand>
{
    public CorrectTransactionReferenceCommandValidator()
    {
        RuleFor(x => x.TransactionId).NotEmpty();
        RuleFor(x => x.NewReferenceNumber).MaximumLength(100);
        RuleFor(x => x.NewReasonCode).MaximumLength(100);
    }
}
