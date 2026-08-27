using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.SetWarehouseActive;

public sealed record SetWarehouseActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:warehouses:write";

    public string EntityName => "Warehouse";

    public string? EntityId => Id.ToString();
}
