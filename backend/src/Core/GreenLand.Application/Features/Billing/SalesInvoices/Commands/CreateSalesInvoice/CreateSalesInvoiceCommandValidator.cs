using FluentValidation;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;

public sealed class CreateSalesInvoiceCommandValidator : AbstractValidator<CreateSalesInvoiceCommand>
{
    public CreateSalesInvoiceCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.ReceivableAccountId).NotEmpty();
        RuleFor(x => x.RevenueAccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
    }
}
