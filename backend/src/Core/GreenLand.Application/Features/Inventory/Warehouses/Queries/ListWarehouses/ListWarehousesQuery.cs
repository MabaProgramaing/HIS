using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Warehouses.DTOs;

namespace GreenLand.Application.Features.Inventory.Warehouses.Queries.ListWarehouses;

public sealed record ListWarehousesQuery(bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<WarehouseDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:warehouses:read";
}
