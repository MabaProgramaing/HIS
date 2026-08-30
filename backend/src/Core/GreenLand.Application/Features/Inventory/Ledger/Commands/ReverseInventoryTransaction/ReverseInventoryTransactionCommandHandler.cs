using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.ReverseInventoryTransaction;

/// <summary>
/// Corrections never mutate or delete a posted transaction (spec rule 2 / section 165) -- they post
/// a new entry of the opposite direction, linked back via ReversalOfTransactionId.
/// </summary>
public sealed class ReverseInventoryTransactionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<ReverseInventoryTransactionCommand, Result<Guid>>
{
    // Runs inside TransactionBehavior's per-command transaction; the advisory lock it takes is
    // transaction-scoped, so it holds until that transaction commits or rolls back.
    public async Task<Result<Guid>> Handle(ReverseInventoryTransactionCommand request, CancellationToken cancellationToken)
    {
        var original = await dbContext.InventoryTransactions.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TransactionId, cancellationToken);

        if (original is null)
            return Result.Failure<Guid>(Error.NotFound("InventoryTransaction.NotFound", $"Transaction '{request.TransactionId}' was not found."));

        var alreadyReversed = await dbContext.InventoryTransactions.AsNoTracking()
            .AnyAsync(t => t.ReversalOfTransactionId == request.TransactionId, cancellationToken);

        if (alreadyReversed)
            return Result.Failure<Guid>(Error.Conflict("InventoryTransaction.AlreadyReversed", "This transaction has already been reversed."));

        await concurrencyLock.AcquireAsync(original.ItemId, original.WarehouseId, cancellationToken);

        var reversalIsInbound = !InventoryTransaction.IsInbound(original.Type);
        var reversalType = reversalIsInbound ? InventoryTransactionType.PositiveAdjustment : InventoryTransactionType.NegativeAdjustment;

        if (!reversalIsInbound)
        {
            var currentBalance = await GetStockBalanceQueryHandler.ComputeBalanceAsync(
                dbContext, original.ItemId, original.WarehouseId, cancellationToken);

            if (currentBalance - original.Quantity < 0)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "InventoryTransaction.InsufficientStock",
                    $"Cannot reverse this transaction -- only {currentBalance} is currently on hand, but reversal would remove {original.Quantity}."));
            }
        }

        var reversal = InventoryTransaction.Create(
            reversalType,
            original.ItemId,
            original.WarehouseId,
            original.Quantity,
            original.LocationId,
            original.ReferenceNumber,
            request.ReasonCode,
            reversalOfTransactionId: original.Id);

        await unitOfWork.Repository<InventoryTransaction>().AddAsync(reversal, cancellationToken);
        await GreenLand.Application.Features.Inventory.Common.StockBalanceProjector.ApplyAsync(dbContext, reversal, cancellationToken);
        await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.ApplyAsync(dbContext, reversal, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reversal.Id);
    }
}
