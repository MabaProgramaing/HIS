using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;

public sealed record WarehouseTransferSummaryDto(
    Guid Id,
    string Number,
    string SourceWarehouseName,
    string? SourceWarehouseArabicName,
    string DestinationWarehouseName,
    string? DestinationWarehouseArabicName,
    WarehouseTransferStatus Status,
    string? ReferenceNumber,
    DateTimeOffset CreatedAt);
