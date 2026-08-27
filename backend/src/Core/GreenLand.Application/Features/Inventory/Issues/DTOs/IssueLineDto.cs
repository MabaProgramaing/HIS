namespace GreenLand.Application.Features.Inventory.Issues.DTOs;

public sealed record IssueLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    decimal Quantity,
    string? ReferenceNumber,
    string? ReasonCode,
    Guid? DestinationWarehouseId,
    string? DestinationWarehouseCode,
    string? DestinationWarehouseName,
    string? DestinationWarehouseArabicName,
    string? LotNumber,
    DateOnly? ExpiryDate,
    DateTimeOffset CreatedAt,
    string? CreatedBy);
