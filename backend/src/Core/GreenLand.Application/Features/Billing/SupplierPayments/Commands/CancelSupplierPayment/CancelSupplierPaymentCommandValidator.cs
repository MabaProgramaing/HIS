using FluentValidation;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.CancelSupplierPayment;

public sealed class CancelSupplierPaymentCommandValidator : AbstractValidator<CancelSupplierPaymentCommand>
{
    public CancelSupplierPaymentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
