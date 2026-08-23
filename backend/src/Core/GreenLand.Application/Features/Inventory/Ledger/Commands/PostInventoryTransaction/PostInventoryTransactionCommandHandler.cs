using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;
using GreenLand.Domain.Entities.Inventory;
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
    public async Task<Result<Guid>> Handle(PostInventoryTransactionCommand request, CancellationToken cancellationToken) =>
        await unitOfWork.ExecuteInTransactionAsync(ct => HandleInTransactionAsync(request, ct), cancellationToken);

    private async Task<Result<Guid>> HandleInTransactionAsync(PostInventoryTransactionCommand request, CancellationToken cancellationToken)
    {
        await concurrencyLock.AcquireAsync(request.ItemId, request.WarehouseId, cancellationToken);

        var itemExists = await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken);

        if (!itemExists)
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

        if (!InventoryTransaction.IsInbound(request.Type))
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

        var transaction = InventoryTransaction.Create(
            request.Type,
            request.ItemId,
            request.WarehouseId,
            request.Quantity,
            request.LocationId,
            request.ReferenceNumber,
            request.ReasonCode);

        await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transaction.Id);
    }
}
