using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.CycleCounts.DTOs;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Queries.GetCycleCountById;

public sealed record GetCycleCountByIdQuery(Guid Id) : IQuery<Result<CycleCountDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:cycle-counts:read";
}
