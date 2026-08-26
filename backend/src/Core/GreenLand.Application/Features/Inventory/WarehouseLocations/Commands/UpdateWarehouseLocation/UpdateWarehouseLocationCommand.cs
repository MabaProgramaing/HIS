using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.UpdateWarehouseLocation;

public sealed record UpdateWarehouseLocationCommand(Guid Id, string Name, string? ArabicName = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:warehouse-locations:write";
}
