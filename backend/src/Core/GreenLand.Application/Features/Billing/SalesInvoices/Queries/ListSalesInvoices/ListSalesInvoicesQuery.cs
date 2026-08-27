using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesInvoices.DTOs;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListSalesInvoices;

public sealed record ListSalesInvoicesQuery(Guid? CustomerId = null) : IQuery<Result<IReadOnlyList<SalesInvoiceDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:read";
}
