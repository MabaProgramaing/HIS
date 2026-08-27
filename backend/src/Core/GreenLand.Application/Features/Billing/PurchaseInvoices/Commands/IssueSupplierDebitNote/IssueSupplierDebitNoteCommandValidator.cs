using FluentValidation;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;

public sealed class IssueSupplierDebitNoteCommandValidator : AbstractValidator<IssueSupplierDebitNoteCommand>
{
    public IssueSupplierDebitNoteCommandValidator()
    {
        RuleFor(x => x.PurchaseInvoiceId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
