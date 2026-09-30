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
        // The reason is what the audit row carries; a one-word excuse is not a reason.
        RuleFor(x => x.OverrideReason).MinimumLength(10).MaximumLength(500).When(x => !string.IsNullOrWhiteSpace(x.OverrideReason));
    }
}
