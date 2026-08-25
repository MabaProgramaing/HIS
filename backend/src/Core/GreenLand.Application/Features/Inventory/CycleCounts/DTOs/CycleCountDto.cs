using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.CycleCounts.DTOs;

public sealed record CycleCountLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    decimal ExpectedQuantity,
    decimal? CountedQuantity,
    decimal? Variance);

public sealed record CycleCountDto(
    Guid Id,
    string Number,
    Guid WarehouseId,
    string WarehouseName,
    DateOnly ScheduledDate,
    CycleCountStatus Status,
    string? Notes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<CycleCountLineDto> Lines);
