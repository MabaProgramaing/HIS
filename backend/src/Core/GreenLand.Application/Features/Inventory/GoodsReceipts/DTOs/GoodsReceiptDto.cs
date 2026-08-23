namespace GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;

public sealed record GoodsReceiptDto(
    Guid Id,
    string Number,
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    DateTimeOffset ReceivedAt,
    string? ReferenceNumber,
    IReadOnlyList<GoodsReceiptLineDto> Lines);
