using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.WarehouseLocations.DTOs;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.ListWarehouseLocations;

public sealed record ListWarehouseLocationsQuery(Guid WarehouseId, bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<WarehouseLocationDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:warehouse-locations:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}
