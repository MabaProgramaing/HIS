using FluentValidation;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;

public sealed class CreatePurchaseInvoiceCommandValidator : AbstractValidator<CreatePurchaseInvoiceCommand>
{
    public CreatePurchaseInvoiceCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        // Null means "resolve from the PurchaseInvoicePosted posting rule" (spec §83) -- only an
        // explicitly-empty guid is rejected here; PostingRuleResolver enforces that a real account
        // ends up available either way.
        RuleFor(x => x.PayableAccountId).NotEqual(Guid.Empty).When(x => x.PayableAccountId is not null);
        RuleFor(x => x.ExpenseAccountId).NotEqual(Guid.Empty).When(x => x.ExpenseAccountId is not null);
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.SupplierInvoiceNumber).MaximumLength(64);
    }
}
