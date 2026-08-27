using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouse;

public sealed record UpdateWarehouseCommand(
    Guid Id,
    string Name,
    WarehouseType Type = WarehouseType.MainWarehouse,
    string? ArabicName = null,
    string? AddressLine1 = null,
    string? AddressLine2 = null,
    string? City = null,
    string? Region = null,
    string? ManagerName = null,
    string? ManagerContact = null,
    string? CapacityNotes = null,
    bool IsDepartmentDestination = false,
    Guid? FacilityId = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:warehouses:write";

    public string EntityName => "Warehouse";

    public string? EntityId => Id.ToString();
}
