using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListPurchaseInvoices;

/// <summary>BranchId/CompanyId are forced to the caller's own assigned data scope where a restriction
/// applies (spec §60), regardless of what is asked for here.</summary>
public sealed record ListPurchaseInvoicesQuery(Guid? SupplierId = null)
    : IQuery<Result<IReadOnlyList<PurchaseInvoiceDto>>>, IRequirePermission, IBranchScopedQuery, ICompanyScopedQuery
{
    public string PermissionCode => "billing:purchase-invoices:read";

    public Guid? BranchId { get; set; }

    public Guid? CompanyId { get; set; }
}
