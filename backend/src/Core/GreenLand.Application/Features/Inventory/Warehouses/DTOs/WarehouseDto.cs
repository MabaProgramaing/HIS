using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.Warehouses.DTOs;

public sealed record WarehouseDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    bool IsActive,
    WarehouseType Type,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? Region,
    string? ManagerName,
    string? ManagerContact,
    string? CapacityNotes,
    bool IsDepartmentDestination,
    Guid? FacilityId);
