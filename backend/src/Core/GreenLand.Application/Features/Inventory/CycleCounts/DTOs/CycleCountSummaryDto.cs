using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.CycleCounts.DTOs;

public sealed record CycleCountSummaryDto(
    Guid Id,
    string Number,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    DateOnly ScheduledDate,
    CycleCountStatus Status,
    int LineCount,
    DateTimeOffset CreatedAt);
