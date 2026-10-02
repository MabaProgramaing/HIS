using FluentValidation;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.OverridePurchaseInvoiceMatch;

public sealed class OverridePurchaseInvoiceMatchCommandValidator : AbstractValidator<OverridePurchaseInvoiceMatchCommand>
{
    public OverridePurchaseInvoiceMatchCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}
