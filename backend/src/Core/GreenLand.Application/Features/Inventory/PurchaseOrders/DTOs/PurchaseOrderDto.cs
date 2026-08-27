using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;

public sealed record PurchaseOrderDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string SupplierName,
    string? SupplierArabicName,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    PurchaseOrderStatus Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PurchaseOrderLineDto> Lines);
