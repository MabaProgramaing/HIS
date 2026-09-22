using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;

/// <param name="ExpenseAccountId">Left null, resolved from the "PurchaseInvoicePosted" posting rule's
/// debit side (spec §83) -- see <c>PostingRuleResolver</c>. An explicit value here always wins.</param>
/// <param name="PayableAccountId">Same fallback as <paramref name="ExpenseAccountId"/>, the rule's credit side.</param>
public sealed record CreatePurchaseInvoiceCommand(
    Guid SupplierId,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    Guid? PayableAccountId,
    Guid? ExpenseAccountId,
    decimal Amount,
    string? Description,
    string? SupplierInvoiceNumber = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:write";
}
