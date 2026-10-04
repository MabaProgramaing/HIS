using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;

/// <summary>
/// Posts a warehouse-to-warehouse transfer atomically: one TransferOut InventoryTransaction leg at
/// the source warehouse and one matched TransferIn leg at the destination, for every line, all
/// inside the one DB transaction TransactionBehavior opens per command (the handler must NOT open
/// its own -- see PostInventoryTransactionCommandHandler). Before posting anything, every line's
/// requested quantity is checked against the source warehouse's actual on-hand balance; if ANY line
/// would go negative, the WHOLE command fails with one aggregated error listing every shortfall
/// (not just the first one found), so the caller can fix every problem line at once instead of
/// re-submitting repeatedly. A transfer touches two (item, warehouse) pairs per line -- the
/// concurrency lock for each is acquired in a consistent order (sorted by warehouse id, then item
/// id) across the whole batch so two concurrent transfers between the same two warehouses in
/// opposite directions can never deadlock each other.
/// </summary>
public sealed class CreateWarehouseTransferCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateWarehouseTransferCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWarehouseTransferCommand request, CancellationToken cancellationToken)
    {
        var sourceExists = await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.SourceWarehouseId, cancellationToken);

        if (!sourceExists)
            return Result.Failure<Guid>(Error.Validation("WarehouseTransfer.InvalidSourceWarehouse", "The specified source warehouse does not exist."));

        var destinationExists = await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.DestinationWarehouseId, cancellationToken);

        if (!destinationExists)
            return Result.Failure<Guid>(Error.Validation("WarehouseTransfer.InvalidDestinationWarehouse", "The specified destination warehouse does not exist."));

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();

        var itemsById = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        if (itemsById.Count != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("WarehouseTransfer.InvalidItem", "One or more specified items do not exist."));

        // Aggregate every requested quantity per item first (a transfer could theoretically list the
        // same item twice), then compare the aggregate against the source warehouse's actual on-hand
        // balance -- materialize-then-group the ledger rows, never GroupBy directly against IQueryable
        // (see GetWarehouseShortagesQueryHandler for why: SQLite/Postgres provider translation of
        // conditional Sum inside GroupBy is unreliable when done server-side).
        var requestedByItem = request.Lines
            .GroupBy(l => l.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

        var ledgerRows = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.WarehouseId == request.SourceWarehouseId && itemIds.Contains(t.ItemId))
            .Select(t => new { t.ItemId, t.Type, t.Quantity })
            .ToListAsync(cancellationToken);

        var balanceByItem = ledgerRows
            .GroupBy(t => t.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity));

        var shortfalls = requestedByItem
            .Select(kvp => new
            {
                ItemId = kvp.Key,
                Requested = kvp.Value,
                OnHand = balanceByItem.GetValueOrDefault(kvp.Key, 0m)
            })
            .Where(x => x.Requested > x.OnHand)
            .ToList();

        if (shortfalls.Count > 0)
        {
            var detail = string.Join("; ", shortfalls.Select(s =>
                $"{itemsById[s.ItemId].Code} ({itemsById[s.ItemId].Name}): requested {s.Requested}, only {s.OnHand} on hand"));

            return Result.Failure<Guid>(Error.Conflict(
                "WarehouseTransfer.InsufficientStock",
                $"Cannot transfer -- insufficient stock at the source warehouse for {shortfalls.Count} item(s): {detail}."));
        }

        var number = await documentNumberGenerator.GenerateAsync("TRANSFER", cancellationToken);

        var transfer = WarehouseTransfer.Create(
            _ => number,
            request.SourceWarehouseId,
            request.DestinationWarehouseId,
            request.ReferenceNumber);

        foreach (var line in request.Lines)
            transfer.AddLine(line.ItemId, line.Quantity);

        transfer.MarkPosted();

        await unitOfWork.Repository<WarehouseTransfer>().AddAsync(transfer, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Acquire every (item, warehouse) lock for this batch up front, in a fixed order, before
        // posting any ledger leg, so two concurrent transfers between the same two warehouses (in
        // either direction) always request locks in the same sequence and can't deadlock each other.
        //
        // The ordering itself moved into ConcurrencyLockOrdering (HIS-162): this handler wrote the
        // protocol out by hand and was right, a second handler copied it and was right, and a third
        // walked client-submitted order and was not. One copy is now the only copy.
        await concurrencyLock.AcquireAllAsync(
            itemIds.SelectMany(itemId => new[]
            {
                (ItemId: itemId, WarehouseId: request.SourceWarehouseId),
                (ItemId: itemId, WarehouseId: request.DestinationWarehouseId)
            }),
            cancellationToken);

        foreach (var line in request.Lines)
        {
            var transferOut = InventoryTransaction.Create(
                InventoryTransactionType.TransferOut,
                line.ItemId,
                request.SourceWarehouseId,
                line.Quantity,
                referenceNumber: transfer.Number);

            var transferIn = InventoryTransaction.Create(
                InventoryTransactionType.TransferIn,
                line.ItemId,
                request.DestinationWarehouseId,
                line.Quantity,
                referenceNumber: transfer.Number);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transferOut, cancellationToken);
            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transferIn, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.StockBalanceProjector.ApplyAsync(dbContext, transferOut, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.StockBalanceProjector.ApplyAsync(dbContext, transferIn, cancellationToken);

            // Spec §25.2: an internal transfer preserves cost and creates no new purchase cost. The
            // out leg relieves the source at its own average, and the destination absorbs exactly
            // that figure -- so moving stock between two warehouses cannot change what it is worth.
            var movedCurrency = await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.CurrencyOfAsync(
                dbContext, transferOut.ItemId, transferOut.WarehouseId, cancellationToken);
            await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.ApplyAsync(dbContext, transferOut, cancellationToken);
            if (transferOut.UnitCost is { } movedCost)
            {
                await GreenLand.Application.Features.Inventory.Common.InventoryCostProjector.AbsorbAsync(
                    dbContext, transferIn, movedCost, movedCurrency, cancellationToken);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transfer.Id);
    }
}
