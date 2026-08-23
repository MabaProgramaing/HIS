using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.ReverseInventoryTransaction;

public sealed class ReverseInventoryTransactionCommandValidator : AbstractValidator<ReverseInventoryTransactionCommand>
{
    public ReverseInventoryTransactionCommandValidator()
    {
        RuleFor(x => x.TransactionId).NotEmpty();
        RuleFor(x => x.ReasonCode).NotEmpty().MaximumLength(64);
    }
}
