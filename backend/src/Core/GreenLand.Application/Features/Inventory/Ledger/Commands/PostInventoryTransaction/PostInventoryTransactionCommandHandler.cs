using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;

/// <summary>
/// The only sanctioned way to change inventory: appends an immutable ledger entry. Never updates a
/// StockBalance table directly -- balance is always derived by summing the ledger (see
/// GetStockBalanceQueryHandler). The DB transaction alone runs at Postgres's default Read Committed
/// isolation, which would NOT stop two concurrent issues from both reading the same balance before
/// either commits -- so a Postgres advisory lock keyed on (item, warehouse) serializes the
/// read-balance-then-insert sequence for a given item/warehouse pair without escalating isolation
/// (and therefore lock contention) for the whole transaction.
/// </summary>
public sealed class PostInventoryTransactionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<PostInventoryTransactionCommand, Result<Guid>>
{
    // Runs inside TransactionBehavior's per-command transaction; the advisory lock below is
    // transaction-scoped, so it holds until that transaction commits or rolls back.
    public async Task<Result<Guid>> Handle(PostInventoryTransactionCommand request, CancellationToken cancellationToken)
    {
        await concurrencyLock.AcquireAsync(request.ItemId, request.WarehouseId, cancellationToken);

        var item = await dbContext.Items.AsNoTracking()
            .Select(i => new { i.Id, i.LotTrackingRequired, i.ExpiryTrackingRequired, i.MinQuantity })
            .FirstOrDefaultAsync(i => i.Id == request.ItemId, cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.Validation("InventoryTransaction.InvalidItem", "The specified item does not exist."));

        var warehouseExists = await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken);

        if (!warehouseExists)
            return Result.Failure<Guid>(Error.Validation("InventoryTransaction.InvalidWarehouse", "The specified warehouse does not exist."));

        if (request.LocationId is not null)
        {
            var locationValid = await dbContext.WarehouseLocations.AsNoTracking()
                .AnyAsync(l => l.Id == request.LocationId && l.WarehouseId == request.WarehouseId, cancellationToken);

            if (!locationValid)
                return Result.Failure<Guid>(Error.Validation("InventoryTransaction.InvalidLocation", "The specified location does not belong to the warehouse."));
        }

        if (request.DestinationWarehouseId is not null)
        {
            var destinationExists = await dbContext.Warehouses.AsNoTracking()
                .AnyAsync(w => w.Id == request.DestinationWarehouseId, cancellationToken);

            if (!destinationExists)
                return Result.Failure<Guid>(Error.Validation("InventoryTransaction.InvalidDestinationWarehouse", "The specified destination warehouse does not exist."));
        }

        if (InventoryTransaction.IsInbound(request.Type))
        {
            if (item.LotTrackingRequired && string.IsNullOrWhiteSpace(request.LotNumber))
            {
                return Result.Failure<Guid>(Error.Validation(
                    "InventoryTransaction.LotNumberRequired", "This item requires a lot number to be recorded on receipt."));
            }

            if (item.ExpiryTrackingRequired && request.ExpiryDate is null)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "InventoryTransaction.ExpiryDateRequired", "This item requires an expiry date to be recorded on receipt."));
            }
        }
        else
        {
            // Negative inventory is prohibited by default (spec rule 1 / section 75) -- outbound
            // transactions may never take on-hand quantity below zero.
            var currentBalance = await GetStockBalanceQueryHandler.ComputeBalanceAsync(
                dbContext, request.ItemId, request.WarehouseId, cancellationToken);

            if (currentBalance - request.Quantity < 0)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "InventoryTransaction.InsufficientStock",
                    $"Cannot post a quantity of {request.Quantity} -- only {currentBalance} is currently on hand."));
            }
        }

        // Resolve or create the StockLot for a lotted movement so lot-level balance, FEFO and recall
        // tracing have a real anchor (spec §35). Inbound movements may enrich a lot's attributes;
        // an outbound movement just references the lot it draws from.
        StockLot? stockLot = null;
        if (!string.IsNullOrWhiteSpace(request.LotNumber))
        {
            stockLot = await StockLotResolver.ResolveOrCreateAsync(
                dbContext, request.ItemId, request.LotNumber, request.ExpiryDate,
                manufacturingDate: null, manufacturerId: null, countryOfOrigin: null,
                supplierId: null, goodsReceiptId: null, cancellationToken);
        }

        var transaction = InventoryTransaction.Create(
            request.Type,
            request.ItemId,
            request.WarehouseId,
            request.Quantity,
            request.LocationId,
            request.ReferenceNumber,
            request.ReasonCode,
            lotNumber: request.LotNumber,
            expiryDate: request.ExpiryDate,
            destinationWarehouseId: request.DestinationWarehouseId,
            stockLotId: stockLot?.Id);

        await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);

        if (request.Type == InventoryTransactionType.Issue)
            transaction.RaiseIssued();

        // After an outbound movement, flag a reorder-point breach for the future notification
        // platform + replenishment planning (spec §19.1 / §36 StockLowDetected).
        if (!InventoryTransaction.IsInbound(request.Type) && item.MinQuantity is { } reorderPoint)
        {
            var balanceAfter = await GetStockBalanceQueryHandler.ComputeBalanceAsync(
                dbContext, request.ItemId, request.WarehouseId, cancellationToken) - request.Quantity;

            if (balanceAfter <= reorderPoint)
                transaction.RaiseStockLow(balanceAfter, reorderPoint);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
