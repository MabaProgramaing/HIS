using FluentValidation;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.RemovePurchaseOrderLine;

public sealed class RemovePurchaseOrderLineCommandValidator : AbstractValidator<RemovePurchaseOrderLineCommand>
{
    public RemovePurchaseOrderLineCommandValidator()
    {
        RuleFor(x => x.PurchaseOrderId).NotEmpty();
        RuleFor(x => x.LineId).NotEmpty();
    }
}
