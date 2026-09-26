using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;

public sealed record GoodsReceiptSummaryDto(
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
    PackageCondition PackageCondition,
    int LineCount,
    int OpenDiscrepancyCount);
