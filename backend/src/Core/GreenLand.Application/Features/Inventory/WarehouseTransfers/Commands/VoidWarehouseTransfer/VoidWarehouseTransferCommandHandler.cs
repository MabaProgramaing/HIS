using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.VoidWarehouseTransfer;

/// <summary>
/// Runs inside TransactionBehavior's per-command transaction; the handler must NOT open its own.
/// Reversing a transfer takes stock back OUT of the destination warehouse (it landed there via the
/// original TransferIn leg) and puts it back IN at the source -- so the negative-balance guard runs
/// against the destination's on-hand balance, mirroring CreateWarehouseTransferCommandHandler's own
/// guard against the source balance when the transfer was first posted.
/// </summary>
public sealed class VoidWarehouseTransferCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<VoidWarehouseTransferCommand, Result>
{
    public async Task<Result> Handle(VoidWarehouseTransferCommand request, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.WarehouseTransfers
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transfer is null)
            return Result.Failure(Error.NotFound("WarehouseTransfer.NotFound", $"Warehouse transfer '{request.Id}' was not found."));

        if (transfer.Status != WarehouseTransferStatus.Completed)
            return Result.Failure(Error.Conflict("WarehouseTransfer.NotCompleted", $"Cannot void a warehouse transfer in {transfer.Status} status."));

        var itemIds = transfer.Lines.Select(l => l.ItemId).Distinct().ToList();

        // Materialize the ledger before grouping (see GetWarehouseShortagesQueryHandler) so the
        // provider never has to translate a conditional Sum inside GroupBy server-side.
        var destinationLedgerRows = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.WarehouseId == transfer.DestinationWarehouseId && itemIds.Contains(t.ItemId))
            .Select(t => new { t.ItemId, t.Type, t.Quantity })
            .ToListAsync(cancellationToken);

        var destinationBalanceByItem = destinationLedgerRows
            .GroupBy(t => t.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity));

        var reversalQuantityByItem = transfer.Lines
            .GroupBy(l => l.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code })
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var shortfalls = reversalQuantityByItem
            .Select(kvp => new
            {
                ItemId = kvp.Key,
                Reversal = kvp.Value,
                OnHand = destinationBalanceByItem.GetValueOrDefault(kvp.Key, 0m)
            })
            .Where(x => x.Reversal > x.OnHand)
            .ToList();

        if (shortfalls.Count > 0)
        {
            var detail = string.Join("; ", shortfalls.Select(s =>
                $"{itemCodes[s.ItemId]}: reversing {s.Reversal}, only {s.OnHand} on hand at the destination"));

            return Result.Failure(Error.Conflict(
                "WarehouseTransfer.VoidWouldGoNegative",
                $"Cannot void -- reversing this transfer would drive on-hand balance negative for {shortfalls.Count} item(s): {detail}."));
        }

        try
        {
            transfer.Void();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("WarehouseTransfer.NotCompleted", ex.Message));
        }

        unitOfWork.Repository<WarehouseTransfer>().Update(transfer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Every lock this void needs, up front and in the fixed order, before any reversal leg is
        // posted -- via the one shared implementation of the protocol (HIS-162). This handler and the
        // create path each spelled the sort out by hand; a third handler that did not sort is what
        // made copying it a fourth time the wrong answer.
        await concurrencyLock.AcquireAllAsync(
            itemIds.SelectMany(itemId => new[]
            {
                (ItemId: itemId, WarehouseId: transfer.SourceWarehouseId),
                (ItemId: itemId, WarehouseId: transfer.DestinationWarehouseId)
            }),
            cancellationToken);

        foreach (var line in transfer.Lines)
        {
            var reversalOut = InventoryTransaction.Create(
                InventoryTransactionType.TransferOut,
                line.ItemId,
                transfer.DestinationWarehouseId,
                line.Quantity,
                referenceNumber: transfer.Number,
                reasonCode: "WAREHOUSE_TRANSFER_VOID");

            var reversalIn = InventoryTransaction.Create(
                InventoryTransactionType.TransferIn,
                line.ItemId,
                transfer.SourceWarehouseId,
                line.Quantity,
                referenceNumber: transfer.Number,
                reasonCode: "WAREHOUSE_TRANSFER_VOID");

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(reversalOut, cancellationToken);
            await unitOfWork.Repository<InventoryTransaction>().AddAsync(reversalIn, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.StockBalanceProjector.ApplyAsync(dbContext, reversalOut, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.StockBalanceProjector.ApplyAsync(dbContext, reversalIn, cancellationToken);

            // Unwinds the transfer's costing the same way it unwinds its quantities: relieve the
            // warehouse that received, and give the value back to the one that sent.
            var returnedCurrency = await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.CurrencyOfAsync(
                dbContext, reversalOut.ItemId, reversalOut.WarehouseId, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.ApplyAsync(dbContext, reversalOut, cancellationToken);
            if (reversalOut.UnitCost is { } returnedCost)
            {
                await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.AbsorbAsync(
                    dbContext, reversalIn, returnedCost, returnedCurrency, cancellationToken);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
