using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CancelPurchaseInvoice;

public sealed record CancelPurchaseInvoiceCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:write";
}
