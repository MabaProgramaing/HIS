using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.SetWarehouseLocationActive;

public sealed record SetWarehouseLocationActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:warehouse-locations:write";
}
