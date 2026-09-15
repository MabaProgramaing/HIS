using FluentValidation;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.LinkPurchaseInvoiceToGoodsReceipt;

public sealed class LinkPurchaseInvoiceToGoodsReceiptCommandValidator : AbstractValidator<LinkPurchaseInvoiceToGoodsReceiptCommand>
{
    public LinkPurchaseInvoiceToGoodsReceiptCommandValidator()
    {
        RuleFor(x => x.PurchaseInvoiceId).NotEmpty();
        RuleFor(x => x.PurchaseInvoiceReferenceId).NotEmpty();
    }
}
