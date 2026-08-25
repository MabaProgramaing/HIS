namespace GreenLand.Application.Features.Inventory.Issues.DTOs;

public sealed record IssueLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    decimal Quantity,
    string? ReferenceNumber,
    string? ReasonCode,
    DateTimeOffset CreatedAt,
    string? CreatedBy);
