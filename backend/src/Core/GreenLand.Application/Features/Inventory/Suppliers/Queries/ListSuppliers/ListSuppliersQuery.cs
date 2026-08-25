using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Suppliers.DTOs;

namespace GreenLand.Application.Features.Inventory.Suppliers.Queries.ListSuppliers;

public sealed record ListSuppliersQuery(bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<SupplierDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:suppliers:read";
}
