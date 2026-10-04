using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;

/// <summary>
/// Confirming a goods receipt is the one place a PurchaseOrder's received quantities and the
/// inventory ledger change together: for each batch this records the receipt against the PO line
/// (advancing PO status to PartiallyReceived/Received) and posts one Receipt InventoryTransaction.
/// Both happen inside the one DB transaction TransactionBehavior opens per command -- the handler
/// must NOT open its own (nested BeginTransaction throws), and the advisory lock it takes is
/// transaction-scoped so it holds until that pipeline transaction commits.
///
/// A delivery may split one ordered line across several lots, so lines are grouped by PO line for
/// the over-receipt check and posted one ledger entry per batch. Received stock lands in
/// <see cref="StockStatus.PendingInspection"/>, never straight into Available -- the
/// received-not-available rule (spec §6.7/§34); quality inspection (P55) releases it.
/// </summary>
public sealed class CreateGoodsReceiptCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService)
    : IRequestHandler<CreateGoodsReceiptCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateGoodsReceiptCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseOrderId, cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure<Guid>(Error.NotFound("GoodsReceipt.PurchaseOrderNotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));

        var poLineIds = purchaseOrder.Lines.Select(l => l.Id).ToHashSet();

        if (request.Lines.Any(l => !poLineIds.Contains(l.PurchaseOrderLineId)))
            return Result.Failure<Guid>(Error.Validation("GoodsReceipt.InvalidLine", "One or more lines do not belong to the specified purchase order."));

        var itemIds = purchaseOrder.Lines
            .Where(l => request.Lines.Any(r => r.PurchaseOrderLineId == l.Id))
            .Select(l => l.ItemId)
            .Distinct()
            .ToList();

        var itemTrackingFlags = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.LotTrackingRequired, i.ExpiryTrackingRequired, i.UnitsPerCarton })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var effectiveQuantities = new decimal[request.Lines.Count];

        for (var index = 0; index < request.Lines.Count; index++)
        {
            var lineInput = request.Lines[index];
            var poLine = purchaseOrder.Lines.First(l => l.Id == lineInput.PurchaseOrderLineId);
            var flags = itemTrackingFlags[poLine.ItemId];

            if (flags.LotTrackingRequired && string.IsNullOrWhiteSpace(lineInput.LotNumber))
            {
                return Result.Failure<Guid>(Error.Validation(
                    "GoodsReceipt.LotNumberRequired", "This item requires a lot number to be recorded on receipt."));
            }

            if (flags.ExpiryTrackingRequired && lineInput.ExpiryDate is null)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "GoodsReceipt.ExpiryDateRequired", "This item requires an expiry date to be recorded on receipt."));
            }

            if (lineInput.ManufacturingDate is { } mfg && lineInput.ExpiryDate is { } exp && mfg > exp)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "GoodsReceipt.ManufacturingDateAfterExpiry", "Manufacturing date cannot be after the expiry date."));
            }

            if (lineInput.QuantityInCartons.HasValue)
            {
                if (flags.UnitsPerCarton is null)
                {
                    return Result.Failure<Guid>(Error.Validation(
                        "GoodsReceipt.NoCartonConversion",
                        "The specified item has no units-per-carton conversion factor defined; enter the quantity in base units instead."));
                }

                effectiveQuantities[index] = lineInput.QuantityInCartons.Value * flags.UnitsPerCarton.Value;
            }
            else
            {
                effectiveQuantities[index] = lineInput.Quantity!.Value;
            }
        }

        // A lot number identifies one physical batch, so two rows claiming the same lot for the same
        // PO line are the same batch entered twice -- accepting both would post two ledger entries
        // against one lot and silently double the received quantity.
        var duplicateBatch = request.Lines
            .Where(l => !string.IsNullOrWhiteSpace(l.LotNumber))
            .GroupBy(l => (l.PurchaseOrderLineId, LotNumber: l.LotNumber!.Trim().ToUpperInvariant()))
            .Any(g => g.Count() > 1);

        if (duplicateBatch)
        {
            return Result.Failure<Guid>(Error.Validation(
                "GoodsReceipt.DuplicateBatch",
                "The same lot number appears more than once for a single purchase order line; combine those batches into one row."));
        }

        var number = await documentNumberGenerator.GenerateAsync("GRN", cancellationToken);

        var goodsReceipt = GoodsReceipt.Create(
            _ => number,
            purchaseOrder.Id,
            purchaseOrder.WarehouseId,
            dateTimeProvider.UtcNow,
            request.ReferenceNumber,
            request.DeliveryNoteNumber,
            request.InvoiceReference,
            request.ReceivingLocationId,
            currentUserService.UserId,
            request.PackageCondition,
            request.PackageConditionNote,
            request.RecordedTemperatureCelsius,
            request.ColdChainIntact,
            request.Notes);

        // How much over the ordered quantity this delivery may run. Absent a policy the ceiling stays
        // exactly what it always was -- ordered plus bonus -- so nothing changes for anyone who has
        // not asked for a tolerance.
        var tolerance = await ReceiptToleranceResolver.ResolveAsync(
            dbContext, purchaseOrder.SupplierId, purchaseOrder.WarehouseId, cancellationToken);

        // The over-receipt check is per PO line, not per batch: several lots against one ordered
        // line together consume that line's remaining quantity.
        foreach (var group in request.Lines.Select((input, index) => (input, index)).GroupBy(x => x.input.PurchaseOrderLineId))
        {
            var groupQuantity = group.Sum(x => effectiveQuantities[x.index]);

            var orderedQuantity = purchaseOrder.Lines.First(l => l.Id == group.Key).MaxReceivableQuantity;
            var ceiling = tolerance?.CeilingFor(orderedQuantity);

            try
            {
                purchaseOrder.RecordReceipt(group.Key, groupQuantity, ceiling);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid>(Error.Validation("GoodsReceipt.OverReceipt", ex.Message));
            }
        }

        var createdLines = new GoodsReceiptLine[request.Lines.Count];

        for (var index = 0; index < request.Lines.Count; index++)
        {
            var lineInput = request.Lines[index];
            var poLine = purchaseOrder.Lines.First(l => l.Id == lineInput.PurchaseOrderLineId);

            createdLines[index] = goodsReceipt.AddLine(
                lineInput.PurchaseOrderLineId,
                poLine.ItemId,
                effectiveQuantities[index],
                lineInput.BonusQuantity,
                lineInput.UnitCost,
                lineInput.LotNumber,
                lineInput.ExpiryDate,
                lineInput.ManufacturingDate,
                lineInput.ManufacturerId,
                lineInput.CountryOfOrigin,
                lineInput.LocationId);
        }

        foreach (var discrepancy in request.Discrepancies ?? [])
        {
            if (discrepancy.LineIndex is { } lineIndex && (lineIndex < 0 || lineIndex >= createdLines.Length))
            {
                return Result.Failure<Guid>(Error.Validation(
                    "GoodsReceipt.InvalidDiscrepancyLine", "A discrepancy references a receipt line that was not submitted."));
            }

            try
            {
                goodsReceipt.AddDiscrepancy(
                    discrepancy.LineIndex is { } i ? createdLines[i].Id : null,
                    discrepancy.Type,
                    discrepancy.Description,
                    discrepancy.ExpectedQuantity,
                    discrepancy.ActualQuantity,
                    discrepancy.DamagedQuantity,
                    discrepancy.RecordedTemperatureCelsius);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("GoodsReceipt.InvalidDiscrepancy", ex.Message));
            }
        }

        goodsReceipt.MarkReceived(purchaseOrder.WarehouseId, purchaseOrder.TotalOpenQuantity);

        await unitOfWork.Repository<GoodsReceipt>().AddAsync(goodsReceipt, cancellationToken);
        unitOfWork.Repository<PurchaseOrder>().Update(purchaseOrder);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Every lock this receipt needs, taken up front in the fixed order (HIS-162). It used to be one
        // lock per line, acquired as the loop reached it -- and the loop walks request.Lines BY INDEX, in
        // whatever order the client submitted them. So two clients receiving the same purchase order with
        // its lines in different sequences could hold each other's next lock and wait forever. That is
        // not a load-dependent possibility; it is two users doing an ordinary thing in a different order.
        //
        // The work below still runs in the client's order, because the receipt lines pair up with the
        // request lines by index. Only the LOCKING is reordered.
        await concurrencyLock.AcquireAllAsync(
            createdLines.Select(line => (line.ItemId, purchaseOrder.WarehouseId)), cancellationToken);

        for (var index = 0; index < request.Lines.Count; index++)
        {
            var lineInput = request.Lines[index];
            var receiptLine = createdLines[index];

            var stockLot = await StockLotResolver.ResolveOrCreateAsync(
                dbContext, receiptLine.ItemId, lineInput.LotNumber, lineInput.ExpiryDate,
                lineInput.ManufacturingDate, lineInput.ManufacturerId, lineInput.CountryOfOrigin,
                supplierId: purchaseOrder.SupplierId, goodsReceiptId: goodsReceipt.Id, cancellationToken);

            receiptLine.AttachStockLot(stockLot?.Id);

            var transaction = InventoryTransaction.Create(
                InventoryTransactionType.Receipt,
                receiptLine.ItemId,
                purchaseOrder.WarehouseId,
                effectiveQuantities[index],
                locationId: lineInput.LocationId,
                referenceNumber: goodsReceipt.Number,
                lotNumber: lineInput.LotNumber,
                expiryDate: lineInput.ExpiryDate,
                stockLotId: stockLot?.Id,
                stockStatus: receiptLine.ReceivedIntoStatus);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);

            // A receipt is the one movement where money actually changed hands, so it is the only
            // place a new purchase cost enters the average (spec §25.2). A line received without a
            // recorded price leaves the average untouched rather than dragging it toward zero.
            if (receiptLine.UnitCost is { } unitCost and > 0)
            {
                var currency = purchaseOrder.Currency ?? await InventoryCostProjector.BaseCurrencyAsync(dbContext, cancellationToken);
                await InventoryCostProjector.ReceiveAsync(
                    dbContext, transaction, unitCost, currency, cancellationToken, receiptLine.Id);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(goodsReceipt.Id);
    }
}
