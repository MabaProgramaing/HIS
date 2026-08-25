using FluentValidation;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;

public sealed class RecordCustomerPaymentCommandValidator : AbstractValidator<RecordCustomerPaymentCommand>
{
    public RecordCustomerPaymentCommandValidator()
    {
        RuleFor(x => x.SalesInvoiceId).NotEmpty();
        RuleFor(x => x.CashAccountId).NotEmpty();
    }
}
