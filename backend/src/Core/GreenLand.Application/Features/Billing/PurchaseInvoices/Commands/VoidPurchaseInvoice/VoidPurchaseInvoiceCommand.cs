using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.VoidPurchaseInvoice;

public sealed record VoidPurchaseInvoiceCommand(Guid Id, DateOnly VoidDate) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:post";
}
