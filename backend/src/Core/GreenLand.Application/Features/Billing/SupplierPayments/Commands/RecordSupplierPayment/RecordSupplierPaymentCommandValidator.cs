using FluentValidation;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierPayment;

public sealed class RecordSupplierPaymentCommandValidator : AbstractValidator<RecordSupplierPaymentCommand>
{
    public RecordSupplierPaymentCommandValidator()
    {
        RuleFor(x => x.PurchaseInvoiceId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.CashAccountId).NotEmpty();
    }
}
