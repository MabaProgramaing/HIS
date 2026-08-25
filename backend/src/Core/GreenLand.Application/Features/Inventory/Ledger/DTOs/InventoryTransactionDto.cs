using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.Ledger.DTOs;

public sealed record InventoryTransactionDto(
    Guid Id,
    InventoryTransactionType Type,
    Guid ItemId,
    string ItemCode,
    Guid WarehouseId,
    string WarehouseCode,
    Guid? LocationId,
    decimal Quantity,
    string? ReferenceNumber,
    string? ReasonCode,
    Guid? ReversalOfTransactionId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    DateTimeOffset CreatedAt,
    string? CreatedBy);
