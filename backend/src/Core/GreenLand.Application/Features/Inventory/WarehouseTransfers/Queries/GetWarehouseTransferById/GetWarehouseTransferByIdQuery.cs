using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.GetWarehouseTransferById;

public sealed record GetWarehouseTransferByIdQuery(Guid Id) : IQuery<Result<WarehouseTransferDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:transfers:read";
}
