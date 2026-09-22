using FluentValidation;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;

public sealed class CreateSalesInvoiceCommandValidator : AbstractValidator<CreateSalesInvoiceCommand>
{
    public CreateSalesInvoiceCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        // Null means "resolve from the SalesInvoicePosted posting rule" (spec §83) -- only an
        // explicitly-empty guid is rejected here; PostingRuleResolver enforces that a real account
        // ends up available either way.
        RuleFor(x => x.ReceivableAccountId).NotEqual(Guid.Empty).When(x => x.ReceivableAccountId is not null);
        RuleFor(x => x.RevenueAccountId).NotEqual(Guid.Empty).When(x => x.RevenueAccountId is not null);
        RuleFor(x => x.Amount).GreaterThan(0m);
    }
}
