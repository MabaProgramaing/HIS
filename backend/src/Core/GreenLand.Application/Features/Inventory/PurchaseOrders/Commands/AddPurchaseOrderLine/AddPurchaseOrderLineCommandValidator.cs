using FluentValidation;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.AddPurchaseOrderLine;

public sealed class AddPurchaseOrderLineCommandValidator : AbstractValidator<AddPurchaseOrderLineCommand>
{
    public AddPurchaseOrderLineCommandValidator()
    {
        RuleFor(x => x.PurchaseOrderId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.OrderedQuantity).GreaterThan(0).When(x => x.OrderedQuantity.HasValue);
        RuleFor(x => x.OrderedQuantityInCartons).GreaterThan(0).When(x => x.OrderedQuantityInCartons.HasValue);
        RuleFor(x => x.BonusQuantity).GreaterThanOrEqualTo(0).When(x => x.BonusQuantity.HasValue);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0).When(x => x.UnitCost.HasValue);
        RuleFor(x => x)
            .Must(x => x.OrderedQuantity.HasValue ^ x.OrderedQuantityInCartons.HasValue)
            .WithMessage("Exactly one of OrderedQuantity or OrderedQuantityInCartons must be provided.");
    }
}
