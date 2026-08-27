using FluentValidation;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.CancelCustomerPayment;

public sealed class CancelCustomerPaymentCommandValidator : AbstractValidator<CancelCustomerPaymentCommand>
{
    public CancelCustomerPaymentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
