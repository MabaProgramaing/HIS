using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListPurchaseInvoices;

public sealed record ListPurchaseInvoicesQuery(Guid? SupplierId = null) : IQuery<Result<IReadOnlyList<PurchaseInvoiceDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:read";
}
