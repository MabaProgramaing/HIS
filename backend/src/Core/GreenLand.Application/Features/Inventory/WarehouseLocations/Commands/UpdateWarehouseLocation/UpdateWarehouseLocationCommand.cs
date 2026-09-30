using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.UpdateWarehouseLocation;

public sealed record UpdateWarehouseLocationCommand(
    Guid Id,
    string Name,
    string? ArabicName = null,
    StorageLocationType? LocationType = null,
    StorageLocationLevel? Level = null,
    decimal? Capacity = null,
    Guid? AllowedCategoryId = null,
    decimal? MinTemperatureCelsius = null,
    decimal? MaxTemperatureCelsius = null,
    string? SecurityClass = null) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:warehouse-locations:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.WarehouseLocation;

    public string EntityName => "WarehouseLocation";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Location {Id} updated";
}
