using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;

/// <summary>Mirrors <c>IssueCustomerCreditNoteCommand</c> for the AP side (spec §14's Supplier
/// Debit Notes) -- reduces a Posted/PartiallyPaid Purchase Invoice's balance without any cash
/// changing hands, e.g. for damaged goods or a pricing correction the supplier agreed to.</summary>
public sealed record IssueSupplierDebitNoteCommand(
    Guid PurchaseInvoiceId,
    decimal Amount,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:post";
}
