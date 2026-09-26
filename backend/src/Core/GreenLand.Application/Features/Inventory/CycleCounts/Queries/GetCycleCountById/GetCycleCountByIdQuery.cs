using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.CycleCounts.DTOs;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Queries.GetCycleCountById;

public sealed record GetCycleCountByIdQuery(Guid Id) : IQuery<Result<CycleCountDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:cycle-counts:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}
