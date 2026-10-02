using FluentValidation;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Commands.RecordSupplierAdvance;

public sealed class RecordSupplierAdvanceCommandValidator : AbstractValidator<RecordSupplierAdvanceCommand>
{
    public RecordSupplierAdvanceCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.CashAccountId).NotEmpty();
        RuleFor(x => x.AdvanceAccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.PaymentReference).MaximumLength(64);
    }
}
