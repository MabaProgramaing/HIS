using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesInvoices.DTOs;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListSalesInvoices;

/// <summary>BranchId/CompanyId are forced to the caller's own assigned data scope where a restriction
/// applies (spec §60), regardless of what is asked for here.</summary>
public sealed record ListSalesInvoicesQuery(Guid? CustomerId = null)
    : IQuery<Result<IReadOnlyList<SalesInvoiceDto>>>, IRequirePermission, IBranchScopedQuery, ICompanyScopedQuery
{
    public string PermissionCode => "billing:sales-invoices:read";

    public Guid? BranchId { get; set; }

    public Guid? CompanyId { get; set; }
}
