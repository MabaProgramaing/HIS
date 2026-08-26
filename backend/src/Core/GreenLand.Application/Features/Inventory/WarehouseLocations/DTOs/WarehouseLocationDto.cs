namespace GreenLand.Application.Features.Inventory.WarehouseLocations.DTOs;

public sealed record WarehouseLocationDto(Guid Id, Guid WarehouseId, string Code, string Name, string? ArabicName, bool IsActive);
