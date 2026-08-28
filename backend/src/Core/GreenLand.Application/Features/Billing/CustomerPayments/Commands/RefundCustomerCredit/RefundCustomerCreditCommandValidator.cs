using FluentValidation;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RefundCustomerCredit;

public sealed class RefundCustomerCreditCommandValidator : AbstractValidator<RefundCustomerCreditCommand>
{
    public RefundCustomerCreditCommandValidator()
    {
        RuleFor(x => x.CustomerPaymentId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.CashAccountId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
