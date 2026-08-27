using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Suppliers.DTOs;

namespace GreenLand.Application.Features.Billing.Suppliers.Queries.ListSuppliers;

public sealed record ListSuppliersQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<SupplierDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:suppliers:read";
}
