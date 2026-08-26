using FluentValidation;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.ApplyCustomerCredit;

public sealed class ApplyCustomerCreditCommandValidator : AbstractValidator<ApplyCustomerCreditCommand>
{
    public ApplyCustomerCreditCommandValidator()
    {
        RuleFor(x => x.CustomerPaymentId).NotEmpty();
        RuleFor(x => x.SalesInvoiceId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
