using FluentValidation;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RefundSupplierCredit;

public sealed class RefundSupplierCreditCommandValidator : AbstractValidator<RefundSupplierCreditCommand>
{
    public RefundSupplierCreditCommandValidator()
    {
        RuleFor(x => x.SupplierPaymentId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.CashAccountId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
