using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.CreateWarehouseLocation;

public sealed record CreateWarehouseLocationCommand(
    Guid WarehouseId,
    string Code,
    string Name,
    string? ArabicName = null,
    Guid? ParentLocationId = null,
    StorageLocationType LocationType = StorageLocationType.Normal,
    StorageLocationLevel Level = StorageLocationLevel.Logical,
    decimal? Capacity = null,
    Guid? AllowedCategoryId = null,
    decimal? MinTemperatureCelsius = null,
    decimal? MaxTemperatureCelsius = null,
    string? SecurityClass = null) : ICommand<Result<Guid>>, IRequirePermission, IWarehouseScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:warehouse-locations:write";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];

    public string EntityName => "WarehouseLocation";

    public string? Summary => $"Location {Code} created in warehouse {WarehouseId}";
}
