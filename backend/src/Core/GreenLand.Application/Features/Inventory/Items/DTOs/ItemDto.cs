namespace GreenLand.Application.Features.Inventory.Items.DTOs;

public sealed record ItemTagSummaryDto(Guid Id, string Name, string? ArabicName);

public sealed record ItemDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    string? Description,
    string? Barcode,
    string? Gtin,
    string? UdiDeviceIdentifier,
    string? UdiIssuingAgency,
    Guid CategoryId,
    string CategoryName,
    string? CategoryArabicName,
    Guid BaseUomId,
    string BaseUomCode,
    bool LotTrackingRequired,
    bool ExpiryTrackingRequired,
    bool SerialTrackingRequired,
    Guid? ManufacturerId,
    string Type,
    decimal? MinQuantity,
    decimal? UnitsPerCarton,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ItemTagSummaryDto> Tags);
