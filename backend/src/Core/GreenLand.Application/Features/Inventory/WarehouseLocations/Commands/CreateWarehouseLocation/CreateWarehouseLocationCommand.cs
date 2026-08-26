using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.CreateWarehouseLocation;

public sealed record CreateWarehouseLocationCommand(Guid WarehouseId, string Code, string Name, string? ArabicName = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "inventory:warehouse-locations:write";
}
