using FluentValidation;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.ApplySupplierCredit;

public sealed class ApplySupplierCreditCommandValidator : AbstractValidator<ApplySupplierCreditCommand>
{
    public ApplySupplierCreditCommandValidator()
    {
        RuleFor(x => x.SupplierPaymentId).NotEmpty();
        RuleFor(x => x.PurchaseInvoiceId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
