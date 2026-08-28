using FluentValidation;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;

public sealed class CreateGoodsReceiptCommandValidator : AbstractValidator<CreateGoodsReceiptCommand>
{
    public CreateGoodsReceiptCommandValidator()
    {
        RuleFor(x => x.PurchaseOrderId).NotEmpty();
        RuleFor(x => x.ReferenceNumber).MaximumLength(64);
        RuleFor(x => x.DeliveryNoteNumber).MaximumLength(64);
        RuleFor(x => x.InvoiceReference).MaximumLength(64);
        RuleFor(x => x.PackageConditionNote).MaximumLength(512);
        RuleFor(x => x.Notes).MaximumLength(1024);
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
            line.RuleFor(l => l.LotNumber).MaximumLength(64);
            line.RuleFor(l => l.CountryOfOrigin).MaximumLength(64);
        });

        RuleForEach(x => x.Discrepancies).ChildRules(discrepancy =>
        {
            discrepancy.RuleFor(d => d.Type).IsInEnum();
            discrepancy.RuleFor(d => d.Description).NotEmpty().MaximumLength(1024);
            discrepancy.RuleFor(d => d.ExpectedQuantity).GreaterThanOrEqualTo(0).When(d => d.ExpectedQuantity.HasValue);
            discrepancy.RuleFor(d => d.ActualQuantity).GreaterThanOrEqualTo(0).When(d => d.ActualQuantity.HasValue);
            discrepancy.RuleFor(d => d.DamagedQuantity).GreaterThanOrEqualTo(0).When(d => d.DamagedQuantity.HasValue);
        });
    }
}
