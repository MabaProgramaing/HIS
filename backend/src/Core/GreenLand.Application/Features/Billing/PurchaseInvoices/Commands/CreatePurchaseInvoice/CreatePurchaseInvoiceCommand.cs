using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;

public sealed record CreatePurchaseInvoiceCommand(
    Guid SupplierId,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    Guid PayableAccountId,
    Guid ExpenseAccountId,
    decimal Amount,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:write";
}
