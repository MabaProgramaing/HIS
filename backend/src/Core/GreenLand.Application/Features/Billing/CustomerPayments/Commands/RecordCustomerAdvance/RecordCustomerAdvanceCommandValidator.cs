using FluentValidation;

namespace GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerAdvance;

public sealed class RecordCustomerAdvanceCommandValidator : AbstractValidator<RecordCustomerAdvanceCommand>
{
    public RecordCustomerAdvanceCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.CashAccountId).NotEmpty();
        RuleFor(x => x.AdvanceAccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.PaymentReference).MaximumLength(64);
    }
}
