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
/// Both happen inside one DB transaction so a failure partway through leaves neither the PO nor the
/// ledger in a half-updated state.
/// </summary>
public sealed class CreateGoodsReceiptCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<CreateGoodsReceiptCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateGoodsReceiptCommand request, CancellationToken cancellationToken) =>
        await unitOfWork.ExecuteInTransactionAsync(ct => HandleInTransactionAsync(request, ct), cancellationToken);

    private async Task<Result<Guid>> HandleInTransactionAsync(CreateGoodsReceiptCommand request, CancellationToken cancellationToken)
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

        var goodsReceipt = GoodsReceipt.Create(
            id => $"GRN-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            purchaseOrder.Id,
            dateTimeProvider.UtcNow,
            request.ReferenceNumber);

        foreach (var lineInput in request.Lines)
        {
            var poLine = purchaseOrder.Lines.First(l => l.Id == lineInput.PurchaseOrderLineId);

            try
            {
                purchaseOrder.RecordReceipt(lineInput.PurchaseOrderLineId, lineInput.Quantity);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid>(Error.Validation("GoodsReceipt.OverReceipt", ex.Message));
            }

            goodsReceipt.AddLine(lineInput.PurchaseOrderLineId, poLine.ItemId, lineInput.Quantity);
        }

        await unitOfWork.Repository<GoodsReceipt>().AddAsync(goodsReceipt, cancellationToken);
        unitOfWork.Repository<PurchaseOrder>().Update(purchaseOrder);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var lineInput in request.Lines)
        {
            var poLine = purchaseOrder.Lines.First(l => l.Id == lineInput.PurchaseOrderLineId);

            await concurrencyLock.AcquireAsync(poLine.ItemId, purchaseOrder.WarehouseId, cancellationToken);

            var transaction = InventoryTransaction.Create(
                InventoryTransactionType.Receipt,
                poLine.ItemId,
                purchaseOrder.WarehouseId,
                lineInput.Quantity,
                referenceNumber: goodsReceipt.Number);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(goodsReceipt.Id);
    }
}
