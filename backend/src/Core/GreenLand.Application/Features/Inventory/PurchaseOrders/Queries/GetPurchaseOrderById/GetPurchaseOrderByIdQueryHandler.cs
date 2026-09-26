using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderById;

public sealed class GetPurchaseOrderByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPurchaseOrderByIdQuery, Result<PurchaseOrderDto>>
{
    public async Task<Result<PurchaseOrderDto>> Handle(GetPurchaseOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .AsNoTracking()
            .Where(p => p.Id == request.Id)
            .InFacility(dbContext, request.FacilityId, p => p.WarehouseId)
            .Select(p => new
            {
                p.Id,
                p.Number,
                p.SupplierId,
                p.WarehouseId,
                p.Status,
                p.CreatedAt,
                Lines = p.Lines.Select(l => new { l.Id, l.ItemId, l.OrderedQuantity, l.ReceivedQuantity, l.BonusQuantity, l.UnitCost }).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure<PurchaseOrderDto>(Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.Id}' was not found."));

        var supplier = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.Id == purchaseOrder.SupplierId)
            .Select(s => new { s.Name, s.ArabicName })
            .FirstAsync(cancellationToken);

        var warehouse = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == purchaseOrder.WarehouseId)
            .Select(w => new { w.Name, w.ArabicName })
            .FirstAsync(cancellationToken);

        var itemIds = purchaseOrder.Lines.Select(l => l.ItemId).ToList();

        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code })
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var lineDtos = purchaseOrder.Lines
            .Select(l => new PurchaseOrderLineDto(l.Id, l.ItemId, itemCodes[l.ItemId], l.OrderedQuantity, l.ReceivedQuantity, l.BonusQuantity, l.UnitCost))
            .ToList();

        var dto = new PurchaseOrderDto(
            purchaseOrder.Id,
            purchaseOrder.Number,
            purchaseOrder.SupplierId,
            supplier.Name,
            supplier.ArabicName,
            purchaseOrder.WarehouseId,
            warehouse.Name,
            warehouse.ArabicName,
            purchaseOrder.Status,
            purchaseOrder.CreatedAt,
            lineDtos);

        return Result.Success(dto);
    }
}
