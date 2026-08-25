using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;

public sealed class PostInventoryTransactionCommandValidator : AbstractValidator<PostInventoryTransactionCommand>
{
    public PostInventoryTransactionCommandValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.ReferenceNumber).MaximumLength(64);
        RuleFor(x => x.ReasonCode).MaximumLength(64);
        RuleFor(x => x.LotNumber).MaximumLength(100);
    }
}
