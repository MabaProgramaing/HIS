using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.GetGoodsReceiptById;

public sealed class GetGoodsReceiptByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetGoodsReceiptByIdQuery, Result<GoodsReceiptDto>>
{
    public async Task<Result<GoodsReceiptDto>> Handle(GetGoodsReceiptByIdQuery request, CancellationToken cancellationToken)
    {
        var goodsReceipt = await dbContext.GoodsReceipts
            .AsNoTracking()
            .Where(g => g.Id == request.Id)
            .Select(g => new
            {
                g.Id,
                g.Number,
                g.PurchaseOrderId,
                g.ReceivedAt,
                g.ReferenceNumber,
                g.Status,
                Lines = g.Lines.Select(l => new { l.Id, l.PurchaseOrderLineId, l.ItemId, l.Quantity, l.BonusQuantity, l.UnitCost }).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (goodsReceipt is null)
            return Result.Failure<GoodsReceiptDto>(Error.NotFound("GoodsReceipt.NotFound", $"Goods receipt '{request.Id}' was not found."));

        var purchaseOrder = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.Id == goodsReceipt.PurchaseOrderId)
            .Select(p => new { p.Number, p.SupplierId, p.WarehouseId })
            .FirstAsync(cancellationToken);

        var supplier = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.Id == purchaseOrder.SupplierId)
            .Select(s => new { s.Name, s.ArabicName })
            .FirstAsync(cancellationToken);

        var warehouse = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == purchaseOrder.WarehouseId)
            .Select(w => new { w.Name, w.ArabicName })
            .FirstAsync(cancellationToken);

        var itemIds = goodsReceipt.Lines.Select(l => l.ItemId).ToList();

        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code })
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var lineDtos = goodsReceipt.Lines
            .Select(l => new GoodsReceiptLineDto(l.Id, l.PurchaseOrderLineId, l.ItemId, itemCodes[l.ItemId], l.Quantity, l.BonusQuantity, l.UnitCost))
            .ToList();

        var dto = new GoodsReceiptDto(
            goodsReceipt.Id,
            goodsReceipt.Number,
            goodsReceipt.PurchaseOrderId,
            purchaseOrder.Number,
            supplier.Name,
            supplier.ArabicName,
            warehouse.Name,
            warehouse.ArabicName,
            goodsReceipt.ReceivedAt,
            goodsReceipt.ReferenceNumber,
            goodsReceipt.Status,
            lineDtos);

        return Result.Success(dto);
    }
}
