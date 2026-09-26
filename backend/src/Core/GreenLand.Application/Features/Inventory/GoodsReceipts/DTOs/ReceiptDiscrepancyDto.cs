using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;

public sealed record ReceiptDiscrepancyDto(
    Guid Id,
    Guid? GoodsReceiptLineId,
    string? ItemCode,
    ReceiptDiscrepancyType Type,
    string Description,
    decimal? ExpectedQuantity,
    decimal? ActualQuantity,
    decimal? DamagedQuantity,
    decimal? RecordedTemperatureCelsius,
    ReceiptDiscrepancyResolution Resolution,
    string? ResolutionNote,
    DateTimeOffset? ResolvedAt);
