using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;

public sealed record GoodsReceiptDto(
    Guid Id,
    string Number,
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    string SupplierName,
    string? SupplierArabicName,
    string WarehouseName,
    string? WarehouseArabicName,
    DateTimeOffset ReceivedAt,
    string? ReferenceNumber,
    GoodsReceiptStatus Status,
    string? DeliveryNoteNumber,
    string? InvoiceReference,
    Guid? ReceivingLocationId,
    string? ReceivingLocationName,
    Guid? ReceivedByUserId,
    string? ReceivedByUserName,
    PackageCondition PackageCondition,
    string? PackageConditionNote,
    decimal? RecordedTemperatureCelsius,
    bool? ColdChainIntact,
    string? Notes,
    decimal TotalReceivedQuantity,
    bool HasOpenDiscrepancies,
    IReadOnlyList<GoodsReceiptLineDto> Lines,
    IReadOnlyList<ReceiptDiscrepancyDto> Discrepancies);
