using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;

/// <summary>
/// Runs inside TransactionBehavior's per-command transaction; the handler must NOT open its own.
/// The receipt's warehouse comes from its purchase order (a GoodsReceipt has no warehouse of its
/// own -- CreateGoodsReceiptCommandHandler posted every line's Receipt transaction against the PO's
/// WarehouseId, so reversal must target that same warehouse).
/// </summary>
public sealed class VoidGoodsReceiptCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<VoidGoodsReceiptCommand, Result>
{
    public async Task<Result> Handle(VoidGoodsReceiptCommand request, CancellationToken cancellationToken)
    {
        var goodsReceipt = await dbContext.GoodsReceipts
            .Include(g => g.Lines)
            .FirstOrDefaultAsync(g => g.Id == request.Id, cancellationToken);

        if (goodsReceipt is null)
            return Result.Failure(Error.NotFound("GoodsReceipt.NotFound", $"Goods receipt '{request.Id}' was not found."));

        if (goodsReceipt.Status is GoodsReceiptStatus.Voided or GoodsReceiptStatus.Inspected)
            return Result.Failure(Error.Conflict("GoodsReceipt.NotVoidable", $"Cannot void a goods receipt in {goodsReceipt.Status} status."));

        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstAsync(p => p.Id == goodsReceipt.PurchaseOrderId, cancellationToken);

        var warehouseId = purchaseOrder.WarehouseId;

        // Materialize the ledger before grouping (see GetWarehouseShortagesQueryHandler) so the
        // provider never has to translate a conditional Sum inside GroupBy server-side.
        var itemIds = goodsReceipt.Lines.Select(l => l.ItemId).Distinct().ToList();

        var ledgerRows = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.WarehouseId == warehouseId && itemIds.Contains(t.ItemId))
            .Select(t => new { t.ItemId, t.Type, t.Quantity, t.StockStatus })
            .ToListAsync(cancellationToken);

        // Keyed by (item, status): received stock sits in PendingInspection, and Available stock of
        // the same item cannot stand in for it -- reversing against the wrong bucket would drive the
        // receipt's own bucket negative while the totals still looked healthy.
        var balanceByItemStatus = ledgerRows
            .GroupBy(t => (t.ItemId, t.StockStatus))
            .ToDictionary(g => g.Key, g => g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity));

        var reversalQuantityByItem = goodsReceipt.Lines
            .GroupBy(l => (l.ItemId, l.ReceivedIntoStatus))
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code })
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var shortfalls = reversalQuantityByItem
            .Select(kvp => new
            {
                ItemId = kvp.Key.ItemId,
                Status = kvp.Key.ReceivedIntoStatus,
                Reversal = kvp.Value,
                OnHand = balanceByItemStatus.GetValueOrDefault(kvp.Key, 0m)
            })
            .Where(x => x.Reversal > x.OnHand)
            .ToList();

        if (shortfalls.Count > 0)
        {
            var detail = string.Join("; ", shortfalls.Select(s =>
                $"{itemCodes[s.ItemId]} ({s.Status}): reversing {s.Reversal}, only {s.OnHand} on hand"));

            return Result.Failure(Error.Conflict(
                "GoodsReceipt.VoidWouldGoNegative",
                $"Cannot void -- reversing this receipt would drive on-hand balance negative for {shortfalls.Count} item(s): {detail}."));
        }

        try
        {
            goodsReceipt.Void();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("GoodsReceipt.NotVoidable", ex.Message));
        }

        // Give the quantity back to the purchase order: a voided receipt never happened, so the
        // supplier still owes what it claimed to have delivered.
        foreach (var group in goodsReceipt.Lines.GroupBy(l => l.PurchaseOrderLineId))
        {
            try
            {
                purchaseOrder.ReverseReceipt(group.Key, group.Sum(l => l.Quantity));
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure(Error.Conflict("GoodsReceipt.VoidWouldUnderflowOrder", ex.Message));
            }
        }

        unitOfWork.Repository<GoodsReceipt>().Update(goodsReceipt);
        unitOfWork.Repository<PurchaseOrder>().Update(purchaseOrder);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var line in goodsReceipt.Lines)
        {
            await concurrencyLock.AcquireAsync(line.ItemId, warehouseId, cancellationToken);

            var reversal = InventoryTransaction.Create(
                InventoryTransactionType.Issue,
                line.ItemId,
                warehouseId,
                line.Quantity,
                locationId: line.LocationId,
                referenceNumber: goodsReceipt.Number,
                reasonCode: "GOODS_RECEIPT_VOID",
                lotNumber: line.LotNumber,
                expiryDate: line.ExpiryDate,
                stockLotId: line.StockLotId,
                stockStatus: line.ReceivedIntoStatus);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(reversal, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.StockBalanceProjector.ApplyAsync(dbContext, reversal, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.ApplyAsync(dbContext, reversal, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
