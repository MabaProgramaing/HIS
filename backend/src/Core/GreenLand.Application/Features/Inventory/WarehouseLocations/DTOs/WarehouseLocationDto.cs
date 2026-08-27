namespace GreenLand.Application.Features.Inventory.WarehouseLocations.DTOs;

public sealed record WarehouseLocationDto(
    Guid Id,
    Guid WarehouseId,
    Guid? ParentLocationId,
    string Code,
    string Name,
    string? ArabicName,
    string LocationType,
    string Level,
    decimal? Capacity,
    Guid? AllowedCategoryId,
    decimal? MinTemperatureCelsius,
    decimal? MaxTemperatureCelsius,
    string? SecurityClass,
    bool IsActive);
