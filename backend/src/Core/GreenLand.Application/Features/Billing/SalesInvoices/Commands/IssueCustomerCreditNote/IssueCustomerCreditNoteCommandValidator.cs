using FluentValidation;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;

public sealed class IssueCustomerCreditNoteCommandValidator : AbstractValidator<IssueCustomerCreditNoteCommand>
{
    public IssueCustomerCreditNoteCommandValidator()
    {
        RuleFor(x => x.SalesInvoiceId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0m);
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
    }
}
