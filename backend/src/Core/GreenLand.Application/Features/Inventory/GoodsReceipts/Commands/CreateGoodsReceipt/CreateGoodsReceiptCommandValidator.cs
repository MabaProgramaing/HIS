using FluentValidation;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;

public sealed class CreateGoodsReceiptCommandValidator : AbstractValidator<CreateGoodsReceiptCommand>
{
    public CreateGoodsReceiptCommandValidator()
    {
        RuleFor(x => x.PurchaseOrderId).NotEmpty();
        RuleFor(x => x.ReferenceNumber).MaximumLength(64);
        RuleFor(x => x.Lines).NotEmpty();

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.PurchaseOrderLineId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0).When(l => l.Quantity.HasValue);
            line.RuleFor(l => l.QuantityInCartons).GreaterThan(0).When(l => l.QuantityInCartons.HasValue);
            line.RuleFor(l => l.BonusQuantity).GreaterThanOrEqualTo(0).When(l => l.BonusQuantity.HasValue);
            line.RuleFor(l => l.UnitCost).GreaterThanOrEqualTo(0).When(l => l.UnitCost.HasValue);
            line.RuleFor(l => l)
                .Must(l => l.Quantity.HasValue ^ l.QuantityInCartons.HasValue)
                .WithMessage("Exactly one of Quantity or QuantityInCartons must be provided.");
            line.RuleFor(l => l.LotNumber).MaximumLength(100);
        });
    }
}
