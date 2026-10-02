using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;
using GreenLand.Domain.Entities.Inventory;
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
            .InFacility(dbContext, request.FacilityId, g => g.WarehouseId)
            .Select(g => new
            {
                g.Id,
                g.Number,
                g.PurchaseOrderId,
                g.WarehouseId,
                g.ReceivedAt,
                g.ReferenceNumber,
                g.Status,
                g.DeliveryNoteNumber,
                g.InvoiceReference,
                g.ReceivingLocationId,
                g.ReceivedByUserId,
                g.PackageCondition,
                g.PackageConditionNote,
                g.RecordedTemperatureCelsius,
                g.ColdChainIntact,
                g.Notes,
                Lines = g.Lines.Select(l => new
                {
                    l.Id,
                    l.PurchaseOrderLineId,
                    l.ItemId,
                    l.Quantity,
                    l.BonusQuantity,
                    l.UnitCost,
                    l.LotNumber,
                    l.ExpiryDate,
                    l.ManufacturingDate,
                    l.ManufacturerId,
                    l.CountryOfOrigin,
                    l.LocationId,
                    l.StockLotId,
                    l.ReceivedIntoStatus,
                    l.LandedCostPerUnit,
                }).ToList(),
                Discrepancies = g.Discrepancies.Select(d => new
                {
                    d.Id,
                    d.GoodsReceiptLineId,
                    d.Type,
                    d.Description,
                    d.ExpectedQuantity,
                    d.ActualQuantity,
                    d.DamagedQuantity,
                    d.RecordedTemperatureCelsius,
                    d.Resolution,
                    d.ResolutionNote,
                    d.ResolvedAt,
                }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (goodsReceipt is null)
            return Result.Failure<GoodsReceiptDto>(Error.NotFound("GoodsReceipt.NotFound", $"Goods receipt '{request.Id}' was not found."));

        var purchaseOrder = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.Id == goodsReceipt.PurchaseOrderId)
            .Select(p => new { p.Number, p.SupplierId })
            .FirstAsync(cancellationToken);

        var supplier = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.Id == purchaseOrder.SupplierId)
            .Select(s => new { s.Name, s.ArabicName })
            .FirstAsync(cancellationToken);

        var warehouse = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == goodsReceipt.WarehouseId)
            .Select(w => new { w.Name, w.ArabicName })
            .FirstAsync(cancellationToken);

        var itemIds = goodsReceipt.Lines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var manufacturerIds = goodsReceipt.Lines
            .Where(l => l.ManufacturerId.HasValue)
            .Select(l => l.ManufacturerId!.Value)
            .Distinct()
            .ToList();

        var manufacturerNames = await dbContext.Manufacturers.AsNoTracking()
            .Where(m => manufacturerIds.Contains(m.Id))
            .Select(m => new { m.Id, m.Name })
            .ToDictionaryAsync(m => m.Id, m => m.Name, cancellationToken);

        var locationIds = goodsReceipt.Lines
            .Where(l => l.LocationId.HasValue)
            .Select(l => l.LocationId!.Value)
            .Concat(goodsReceipt.ReceivingLocationId is { } r ? [r] : Array.Empty<Guid>())
            .Distinct()
            .ToList();

        var locationNames = await dbContext.WarehouseLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .Select(l => new { l.Id, l.Name })
            .ToDictionaryAsync(l => l.Id, l => l.Name, cancellationToken);

        var receivedByUserName = goodsReceipt.ReceivedByUserId is { } userId
            ? await dbContext.AppUsers.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var lineDtos = goodsReceipt.Lines
            .Select(l => new GoodsReceiptLineDto(
                l.Id,
                l.PurchaseOrderLineId,
                l.ItemId,
                items[l.ItemId].Code,
                items[l.ItemId].Name,
                items[l.ItemId].ArabicName,
                l.Quantity,
                l.BonusQuantity,
                l.UnitCost,
                l.LotNumber,
                l.ExpiryDate,
                l.ManufacturingDate,
                l.ManufacturerId,
                l.ManufacturerId is { } m ? manufacturerNames.GetValueOrDefault(m) : null,
                l.CountryOfOrigin,
                l.LocationId,
                l.LocationId is { } loc ? locationNames.GetValueOrDefault(loc) : null,
                l.StockLotId,
                l.ReceivedIntoStatus,
                l.LandedCostPerUnit,
                l.UnitCost is { } cost ? cost + l.LandedCostPerUnit : null))
            .ToList();

        var itemCodeByLineId = goodsReceipt.Lines.ToDictionary(l => l.Id, l => items[l.ItemId].Code);

        var discrepancyDtos = goodsReceipt.Discrepancies
            .Select(d => new ReceiptDiscrepancyDto(
                d.Id,
                d.GoodsReceiptLineId,
                d.GoodsReceiptLineId is { } lineId ? itemCodeByLineId.GetValueOrDefault(lineId) : null,
                d.Type,
                d.Description,
                d.ExpectedQuantity,
                d.ActualQuantity,
                d.DamagedQuantity,
                d.RecordedTemperatureCelsius,
                d.Resolution,
                d.ResolutionNote,
                d.ResolvedAt))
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
            goodsReceipt.DeliveryNoteNumber,
            goodsReceipt.InvoiceReference,
            goodsReceipt.ReceivingLocationId,
            goodsReceipt.ReceivingLocationId is { } rl ? locationNames.GetValueOrDefault(rl) : null,
            goodsReceipt.ReceivedByUserId,
            receivedByUserName,
            goodsReceipt.PackageCondition,
            goodsReceipt.PackageConditionNote,
            goodsReceipt.RecordedTemperatureCelsius,
            goodsReceipt.ColdChainIntact,
            goodsReceipt.Notes,
            goodsReceipt.Lines.Sum(l => l.Quantity),
            goodsReceipt.Discrepancies.Any(d => d.Resolution == ReceiptDiscrepancyResolution.Pending),
            lineDtos,
            discrepancyDtos);

        return Result.Success(dto);
    }
}
