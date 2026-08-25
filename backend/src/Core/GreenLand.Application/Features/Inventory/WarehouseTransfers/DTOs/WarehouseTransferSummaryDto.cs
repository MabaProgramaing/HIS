using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;

public sealed record WarehouseTransferSummaryDto(
    Guid Id,
    string Number,
    string SourceWarehouseName,
    string DestinationWarehouseName,
    WarehouseTransferStatus Status,
    string? ReferenceNumber,
    DateTimeOffset CreatedAt);
