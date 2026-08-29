using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CompleteCycleCount;

/// <summary>
/// Completes an InProgress cycle count and, for every line whose CountedQuantity differs from its
/// ExpectedQuantity, posts the matching PositiveAdjustment/NegativeAdjustment ledger transaction --
/// reusing the exact same InventoryTransaction.Create posting shape as
/// PostInventoryTransactionCommandHandler rather than introducing a separate adjustment entity or a
/// new transaction type. Each generated transaction is tagged with ReferenceNumber = the cycle
/// count's own number and ReasonCode = "CycleCount", the same cross-reference convention
/// WarehouseTransfer/GoodsReceipt use to link ledger legs back to their originating document. Lines
/// where counted == expected are a no-op (no transaction). CycleCount.Complete() itself already
/// rejects the transition if any line is still uncounted; this handler surfaces that domain
/// exception as a validation error. Runs entirely inside TransactionBehavior's one pipeline
/// transaction -- no nested transaction is opened here, matching CreateWarehouseTransferCommandHandler.
/// </summary>
public sealed class CompleteCycleCountCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<CompleteCycleCountCommand, Result>
{
    public async Task<Result> Handle(CompleteCycleCountCommand request, CancellationToken cancellationToken)
    {
        var cycleCount = await dbContext.CycleCounts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (cycleCount is null)
            return Result.Failure(Error.NotFound("CycleCount.NotFound", $"Cycle count '{request.Id}' was not found."));

        try
        {
            cycleCount.Complete();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("CycleCount.InvalidTransition", ex.Message));
        }

        var varianceLines = cycleCount.Lines.Where(l => l.Variance is not (null or 0)).ToList();

        // Acquire every (item, warehouse) lock up front in a fixed order (sorted by item id), before
        // posting any adjustment, matching CreateWarehouseTransferCommandHandler's deadlock-avoidance
        // pattern.
        foreach (var line in varianceLines.OrderBy(l => l.ItemId))
            await concurrencyLock.AcquireAsync(line.ItemId, cycleCount.WarehouseId, cancellationToken);

        foreach (var line in varianceLines)
        {
            var variance = line.Variance!.Value;

            var transaction = InventoryTransaction.Create(
                variance > 0 ? InventoryTransactionType.PositiveAdjustment : InventoryTransactionType.NegativeAdjustment,
                line.ItemId,
                cycleCount.WarehouseId,
                Math.Abs(variance),
                referenceNumber: cycleCount.Number,
                reasonCode: "CycleCount");

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        }

        unitOfWork.Repository<CycleCount>().Update(cycleCount);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
