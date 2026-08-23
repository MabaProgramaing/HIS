namespace GreenLand.Application.Features.Inventory.Warehouses.DTOs;

public sealed record WarehouseDto(Guid Id, string Code, string Name, bool IsActive);
