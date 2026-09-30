using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;

/// <summary>
/// Runs inside TransactionBehavior's per-command transaction; the handler must NOT open its own.
/// The receipt's warehouse comes from its purchase order (a GoodsReceipt has no warehouse of its
/// own -- CreateGoodsReceiptCommandHandler posted every line's Receipt transaction against the PO's
/// WarehouseId, so reversal must target that same warehouse).
///
/// <b>What a void reverses.</b> A receipt puts stock into PendingInspection. An inspection then
/// moves it on: accepted quantity to Available, rejected quantity to Rejected or Quarantine, and
/// missing quantity nowhere at all. So by the time anyone voids, each unit of the receipt is in one
/// of those buckets -- or has left the building, if it was issued, transferred or dispositioned.
///
/// The void takes each unit back out of the bucket it is actually in, one reversing Issue per
/// (line, status), rather than replaying the inspection backwards leg by leg. Same end state, half
/// the ledger rows, and one precondition that reads plainly: for every (item, status) the receipt
/// still accounts for, the on-hand balance must cover it. Anything short means some of that stock
/// is gone, and a void that drove a bucket negative would be inventing stock to balance the books.
/// </summary>
public sealed class VoidGoodsReceiptCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<VoidGoodsReceiptCommand, Result>
{
    private const string ReasonCode = InventoryReasonCodes.GoodsReceiptVoid;

    public async Task<Result> Handle(VoidGoodsReceiptCommand request, CancellationToken cancellationToken)
    {
        var goodsReceipt = await dbContext.GoodsReceipts
            .Include(g => g.Lines)
            .FirstOrDefaultAsync(g => g.Id == request.Id, cancellationToken);

        if (goodsReceipt is null)
            return Result.Failure(Error.NotFound("GoodsReceipt.NotFound", $"Goods receipt '{request.Id}' was not found."));

        if (goodsReceipt.Status is GoodsReceiptStatus.Voided)
            return Result.Failure(Error.Conflict("GoodsReceipt.NotVoidable", "This goods receipt has already been voided."));

        // A void takes the stock back out at the supplier price the receipt brought it in at. Once landed
        // cost has been capitalised on top, that would strand the landed part in stock value and leave its
        // accrual with nothing behind it -- so the receipt is no longer voidable; return the goods instead.
        if (goodsReceipt.Lines.Any(l => l.LandedCostPerUnit > 0))
            return Result.Failure(Error.Conflict(
                "GoodsReceipt.HasLandedCost",
                "Landed cost has been allocated to this goods receipt, so it can no longer be voided. Record a supplier return instead."));

        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstAsync(p => p.Id == goodsReceipt.PurchaseOrderId, cancellationToken);

        var warehouseId = purchaseOrder.WarehouseId;

        // Completed inspections decided where this receipt's stock went. Draft ones moved nothing
        // and reversed ones were already undone by an earlier void that never completed -- neither
        // is part of the picture.
        var inspections = await dbContext.QualityInspections
            .Include(q => q.Lines)
            .Where(q => q.GoodsReceiptId == goodsReceipt.Id && q.Status == QualityInspectionStatus.Completed)
            .ToListAsync(cancellationToken);

        var reversals = PlanReversals(goodsReceipt, inspections);

        // Materialize the ledger before grouping (see GetWarehouseShortagesQueryHandler) so the
        // provider never has to translate a conditional Sum inside GroupBy server-side.
        var itemIds = goodsReceipt.Lines.Select(l => l.ItemId).Distinct().ToList();

        var ledgerRows = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.WarehouseId == warehouseId && itemIds.Contains(t.ItemId))
            .Select(t => new { t.ItemId, t.Type, t.Quantity, t.StockStatus })
            .ToListAsync(cancellationToken);

        // Keyed by (item, status): received stock sits in PendingInspection, accepted in Available,
        // rejected in Rejected or Quarantine -- and none of them can stand in for another. Reversing
        // against the wrong bucket would drive the receipt's own bucket negative while the totals
        // still looked healthy.
        var balanceByItemStatus = ledgerRows
            .GroupBy(t => (t.ItemId, t.StockStatus))
            .ToDictionary(g => g.Key, g => g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity));

        var reversalByItemStatus = reversals
            .GroupBy(r => (r.Line.ItemId, r.Status))
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity));

        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code })
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var shortfalls = reversalByItemStatus
            .Select(kvp => new
            {
                kvp.Key.ItemId,
                kvp.Key.Status,
                Reversal = kvp.Value,
                OnHand = balanceByItemStatus.GetValueOrDefault(kvp.Key, 0m),
            })
            .Where(x => x.Reversal > x.OnHand)
            .ToList();

        if (shortfalls.Count > 0)
        {
            var detail = string.Join("; ", shortfalls.Select(s =>
                $"{itemCodes[s.ItemId]} ({s.Status}): reversing {s.Reversal}, only {s.OnHand} on hand"));

            // An inspected receipt whose stock has moved on is the case the old rule refused on
            // status alone; now it is refused for the actual reason, with the numbers.
            var code = inspections.Count > 0 ? "GoodsReceipt.NotVoidable" : "GoodsReceipt.VoidWouldGoNegative";

            return Result.Failure(Error.Conflict(
                code,
                $"Cannot void -- reversing this receipt would drive on-hand balance negative for {shortfalls.Count} item(s): {detail}."));
        }

        try
        {
            goodsReceipt.Void();

            foreach (var inspection in inspections)
                inspection.Reverse(goodsReceipt.Number);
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

        foreach (var inspection in inspections)
            unitOfWork.Repository<QualityInspection>().Update(inspection);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // The same protocol as the create path (HIS-162): all the locks first, in the fixed order.
        // A void reverses whatever the receipt contained, so the sequence here follows the receipt's own
        // line order -- which is the client-submitted order of whoever created it.
        await concurrencyLock.AcquireAllAsync(
            reversals.Select(reversal => (reversal.Line.ItemId, warehouseId)), cancellationToken);

        foreach (var reversal in reversals)
        {
            var line = reversal.Line;

            var transaction = InventoryTransaction.Create(
                InventoryTransactionType.Issue,
                line.ItemId,
                warehouseId,
                reversal.Quantity,
                locationId: line.LocationId,
                referenceNumber: goodsReceipt.Number,
                reasonCode: ReasonCode,
                lotNumber: line.LotNumber,
                expiryDate: line.ExpiryDate,
                stockLotId: line.StockLotId,
                stockStatus: reversal.Status);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            // Taken back at what this receipt added, not at whatever the running average has become:
            // the general ledger accrued exactly that amount against goods-received-not-invoiced and
            // needs exactly that amount reversed.
            await InventoryCostProjector.ApplyAsync(
                dbContext, transaction, cancellationToken, line.UnitCost is > 0m ? line.UnitCost : null);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <summary>
    /// Where each receipt line's stock is now, and therefore what has to come back out of where.
    ///
    /// Per line: whatever inspection accepted is in Available; whatever it rejected is in the status
    /// the rejection landed in; whatever it found missing never entered stock and has nothing to
    /// reverse; and whatever it has not looked at yet is still in the status the receipt put it in.
    /// </summary>
    private static List<Reversal> PlanReversals(GoodsReceipt goodsReceipt, IReadOnlyList<QualityInspection> inspections)
    {
        var inspectionLinesByReceiptLine = inspections
            .SelectMany(q => q.Lines)
            .ToLookup(l => l.GoodsReceiptLineId);

        var plan = new List<Reversal>();

        foreach (var line in goodsReceipt.Lines)
        {
            var inspected = 0m;

            foreach (var decision in inspectionLinesByReceiptLine[line.Id])
            {
                inspected += decision.AcceptedQuantity + decision.RejectedQuantity + decision.MissingQuantity;

                if (decision.AcceptedQuantity > 0)
                    plan.Add(new Reversal(line, StockStatus.Available, decision.AcceptedQuantity));

                if (decision.RejectedQuantity > 0)
                    plan.Add(new Reversal(line, decision.RejectedIntoStatus, decision.RejectedQuantity));
            }

            var uninspected = line.Quantity - inspected;

            if (uninspected > 0)
                plan.Add(new Reversal(line, line.ReceivedIntoStatus, uninspected));
        }

        return plan;
    }

    private sealed record Reversal(GoodsReceiptLine Line, StockStatus Status, decimal Quantity);
}
