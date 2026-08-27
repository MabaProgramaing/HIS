using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;

public sealed record WarehouseTransferLineDto(Guid Id, Guid ItemId, string ItemCode, string ItemName, string? ItemArabicName, decimal Quantity);

public sealed record WarehouseTransferDto(
    Guid Id,
    string Number,
    Guid SourceWarehouseId,
    string SourceWarehouseName,
    string? SourceWarehouseArabicName,
    Guid DestinationWarehouseId,
    string DestinationWarehouseName,
    string? DestinationWarehouseArabicName,
    WarehouseTransferStatus Status,
    string? ReferenceNumber,
    DateTimeOffset CreatedAt,
    IReadOnlyList<WarehouseTransferLineDto> Lines);
