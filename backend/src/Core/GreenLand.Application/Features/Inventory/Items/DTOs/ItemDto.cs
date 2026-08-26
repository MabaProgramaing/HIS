namespace GreenLand.Application.Features.Inventory.Items.DTOs;

public sealed record ItemTagSummaryDto(Guid Id, string Name);

public sealed record ItemDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    string? Description,
    string? Barcode,
    Guid CategoryId,
    string CategoryName,
    Guid BaseUomId,
    string BaseUomCode,
    bool LotTrackingRequired,
    bool ExpiryTrackingRequired,
    decimal? MinQuantity,
    decimal? UnitsPerCarton,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ItemTagSummaryDto> Tags);
