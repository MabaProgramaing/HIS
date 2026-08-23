using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;

public sealed record PurchaseOrderSummaryDto(
    Guid Id, string Number, string SupplierName, string WarehouseName, PurchaseOrderStatus Status, DateTimeOffset CreatedAt);
