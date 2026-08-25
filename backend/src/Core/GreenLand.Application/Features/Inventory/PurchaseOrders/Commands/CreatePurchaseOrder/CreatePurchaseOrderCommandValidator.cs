using FluentValidation;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;

public sealed class CreatePurchaseOrderCommandValidator : AbstractValidator<CreatePurchaseOrderCommand>
{
    public CreatePurchaseOrderCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemId).NotEmpty();
            line.RuleFor(l => l.OrderedQuantity).GreaterThan(0).When(l => l.OrderedQuantity.HasValue);
            line.RuleFor(l => l.OrderedQuantityInCartons).GreaterThan(0).When(l => l.OrderedQuantityInCartons.HasValue);
            line.RuleFor(l => l.BonusQuantity).GreaterThanOrEqualTo(0).When(l => l.BonusQuantity.HasValue);
            line.RuleFor(l => l.UnitCost).GreaterThanOrEqualTo(0).When(l => l.UnitCost.HasValue);
            line.RuleFor(l => l)
                .Must(l => l.OrderedQuantity.HasValue ^ l.OrderedQuantityInCartons.HasValue)
                .WithMessage("Exactly one of OrderedQuantity or OrderedQuantityInCartons must be provided.");
        });
    }
}
