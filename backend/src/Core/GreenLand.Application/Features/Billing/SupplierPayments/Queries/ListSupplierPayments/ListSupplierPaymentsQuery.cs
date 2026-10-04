using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SupplierPayments.DTOs;

namespace GreenLand.Application.Features.Billing.SupplierPayments.Queries.ListSupplierPayments;

/// <summary>BranchId/CompanyId are forced to the caller's own assigned data scope where a restriction
/// applies (spec §60), regardless of what is asked for here.</summary>
public sealed record ListSupplierPaymentsQuery(Guid? SupplierId = null)
    : IQuery<Result<IReadOnlyList<SupplierPaymentDto>>>, IRequirePermission, IBranchScopedQuery, ICompanyScopedQuery
{
    public string PermissionCode => "billing:supplier-payments:read";

    public Guid? BranchId { get; set; }

    public Guid? CompanyId { get; set; }
}
