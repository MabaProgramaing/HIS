using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.WarehouseLocations.DTOs;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.ListWarehouseLocations;

public sealed record ListWarehouseLocationsQuery(Guid WarehouseId, bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<WarehouseLocationDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:warehouse-locations:read";
}
