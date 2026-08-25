using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;

public sealed record WarehouseTransferLineDto(Guid Id, Guid ItemId, string ItemCode, string ItemName, decimal Quantity);

public sealed record WarehouseTransferDto(
    Guid Id,
    string Number,
    Guid SourceWarehouseId,
    string SourceWarehouseName,
    Guid DestinationWarehouseId,
    string DestinationWarehouseName,
    WarehouseTransferStatus Status,
    string? ReferenceNumber,
    DateTimeOffset CreatedAt,
    IReadOnlyList<WarehouseTransferLineDto> Lines);
