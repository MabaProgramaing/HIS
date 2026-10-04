using FluentValidation;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;

public sealed class RecordCustomerPaymentCommandValidator : AbstractValidator<RecordCustomerPaymentCommand>
{
    public RecordCustomerPaymentCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.CashAccountId).NotEmpty();
        RuleFor(x => x.Allocations).NotEmpty();

        RuleForEach(x => x.Allocations).ChildRules(allocation =>
        {
            allocation.RuleFor(a => a.SalesInvoiceId).NotEmpty();
            allocation.RuleFor(a => a.Amount).GreaterThan(0m);
        });

        RuleFor(x => x.Allocations)
            .Must(allocations => allocations.Select(a => a.SalesInvoiceId).Distinct().Count() == allocations.Count)
            .WithMessage("Each invoice can only appear once per payment.")
            .When(x => x.Allocations.Count > 0);
        RuleFor(x => x.PaymentReference).MaximumLength(64);
        RuleFor(x => x.ExchangeRate).GreaterThan(0m).When(x => x.ExchangeRate is not null);
    }
}
