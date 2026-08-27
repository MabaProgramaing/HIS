using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;

/// <summary>
/// Confirming a goods receipt is the one place a PurchaseOrder's received quantities and the
/// inventory ledger change together: for each line this records the receipt against the PO line
/// (advancing PO status to PartiallyReceived/Received) and posts one Receipt InventoryTransaction.
/// Both happen inside the one DB transaction TransactionBehavior opens per command -- the handler
/// must NOT open its own (nested BeginTransaction throws), and the advisory lock it takes is
/// transaction-scoped so it holds until that pipeline transaction commits.
/// </summary>
public sealed class CreateGoodsReceiptCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateGoodsReceiptCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateGoodsReceiptCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseOrderId, cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure<Guid>(Error.NotFound("GoodsReceipt.PurchaseOrderNotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));

        var lineIds = request.Lines.Select(l => l.PurchaseOrderLineId).ToList();
        var poLineIds = purchaseOrder.Lines.Select(l => l.Id).ToHashSet();

        if (lineIds.Any(id => !poLineIds.Contains(id)))
            return Result.Failure<Guid>(Error.Validation("GoodsReceipt.InvalidLine", "One or more lines do not belong to the specified purchase order."));

        var itemIds = purchaseOrder.Lines.Where(l => lineIds.Contains(l.Id)).Select(l => l.ItemId).Distinct().ToList();

        var itemTrackingFlags = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.LotTrackingRequired, i.ExpiryTrackingRequired, i.UnitsPerCarton })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var effectiveQuantities = new Dictionary<Guid, decimal>();

        foreach (var lineInput in request.Lines)
        {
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

            if (lineInput.QuantityInCartons.HasValue)
            {
                if (flags.UnitsPerCarton is null)
                {
                    return Result.Failure<Guid>(Error.Validation(
                        "GoodsReceipt.NoCartonConversion",
                        "The specified item has no units-per-carton conversion factor defined; enter the quantity in base units instead."));
                }

                effectiveQuantities[lineInput.PurchaseOrderLineId] = lineInput.QuantityInCartons.Value * flags.UnitsPerCarton.Value;
            }
            else
            {
                effectiveQuantities[lineInput.PurchaseOrderLineId] = lineInput.Quantity!.Value;
            }
        }

        var number = await documentNumberGenerator.GenerateAsync("GRN", cancellationToken);

        var goodsReceipt = GoodsReceipt.Create(
            _ => number,
            purchaseOrder.Id,
            dateTimeProvider.UtcNow,
            request.ReferenceNumber);

        foreach (var lineInput in request.Lines)
        {
            var poLine = purchaseOrder.Lines.First(l => l.Id == lineInput.PurchaseOrderLineId);
            var effectiveQuantity = effectiveQuantities[lineInput.PurchaseOrderLineId];

            try
            {
                purchaseOrder.RecordReceipt(lineInput.PurchaseOrderLineId, effectiveQuantity);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid>(Error.Validation("GoodsReceipt.OverReceipt", ex.Message));
            }

            goodsReceipt.AddLine(lineInput.PurchaseOrderLineId, poLine.ItemId, effectiveQuantity, lineInput.BonusQuantity, lineInput.UnitCost);
        }

        goodsReceipt.MarkReceived(purchaseOrder.WarehouseId);

        await unitOfWork.Repository<GoodsReceipt>().AddAsync(goodsReceipt, cancellationToken);
        unitOfWork.Repository<PurchaseOrder>().Update(purchaseOrder);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var lineInput in request.Lines)
        {
            var poLine = purchaseOrder.Lines.First(l => l.Id == lineInput.PurchaseOrderLineId);

            await concurrencyLock.AcquireAsync(poLine.ItemId, purchaseOrder.WarehouseId, cancellationToken);

            var stockLot = await GreenLand.Application.Features.Inventory.Common.StockLotResolver.ResolveOrCreateAsync(
                dbContext, poLine.ItemId, lineInput.LotNumber, lineInput.ExpiryDate,
                manufacturingDate: null, manufacturerId: null, countryOfOrigin: null,
                supplierId: purchaseOrder.SupplierId, goodsReceiptId: goodsReceipt.Id, cancellationToken);

            var transaction = InventoryTransaction.Create(
                InventoryTransactionType.Receipt,
                poLine.ItemId,
                purchaseOrder.WarehouseId,
                effectiveQuantities[lineInput.PurchaseOrderLineId],
                referenceNumber: goodsReceipt.Number,
                lotNumber: lineInput.LotNumber,
                expiryDate: lineInput.ExpiryDate,
                stockLotId: stockLot?.Id);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(goodsReceipt.Id);
    }
}
