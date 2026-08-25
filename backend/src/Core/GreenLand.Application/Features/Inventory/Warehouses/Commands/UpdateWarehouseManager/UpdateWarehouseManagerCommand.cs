using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouseManager;

/// <summary>
/// Narrow, targeted alternative to <see cref="UpdateWarehouse.UpdateWarehouseCommand"/> for the single
/// most common small edit on a warehouse: updating who manages it and how to reach them after staff
/// turnover. Touches only ManagerName/ManagerContact -- every other field (code, name, type, address,
/// capacity notes, department-destination flag) is left untouched, so callers don't need to round-trip
/// the full warehouse form just to fix a phone number.
/// </summary>
public sealed record UpdateWarehouseManagerCommand(Guid Id, string? ManagerName, string? ManagerContact)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:warehouses:write";

    public string EntityName => "Warehouse";

    public string? EntityId => Id.ToString();
}
