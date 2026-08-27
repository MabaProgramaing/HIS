using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Suppliers.DTOs;

namespace GreenLand.Application.Features.Inventory.Suppliers.Queries.GetSupplierScorecard;

public sealed record GetSupplierScorecardQuery(Guid SupplierId)
    : IQuery<Result<SupplierScorecardDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:reports:read";
}
