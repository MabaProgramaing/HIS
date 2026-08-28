using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;

/// <summary>Reduces a Posted/PartiallyPaid Sales Invoice's balance without any cash changing hands
/// (spec §10's Customer Credit Notes) -- a goodwill adjustment, pricing correction, or similar.
/// Posts its own Journal Entry (Dr the invoice's own revenue account, Cr its receivable account);
/// the invoice's original posting entry stays untouched. No cancellation yet -- mirrors how
/// <c>RecordCustomerPaymentCommand</c> shipped before <c>CancelCustomerPaymentCommand</c> did.</summary>
public sealed record IssueCustomerCreditNoteCommand(
    Guid SalesInvoiceId,
    decimal Amount,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:post";
}
