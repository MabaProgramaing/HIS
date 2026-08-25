using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.CreateCycleCount;

/// <summary>
/// Creates a Planned cycle count and snapshots each line's ExpectedQuantity from the ledger's
/// current on-hand balance for that (item, warehouse) pair -- same materialize-then-aggregate
/// pattern as GetWarehouseShortagesQueryHandler/GetStockOverviewQueryHandler, since Npgsql cannot
/// translate the InventoryTransaction.IsInbound(...) conditional inside a GroupBy/Sum. When
/// ItemIds is omitted, defaults to every item with a non-zero balance in the warehouse; an explicit
/// list counts exactly those items regardless of balance (including zero).
/// </summary>
public sealed class CreateCycleCountCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateCycleCountCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCycleCountCommand request, CancellationToken cancellationToken)
    {
        var warehouseExists = await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken);

        if (!warehouseExists)
            return Result.Failure<Guid>(Error.Validation("CycleCount.InvalidWarehouse", "The specified warehouse does not exist."));

        var ledgerRows = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.WarehouseId == request.WarehouseId)
            .Select(t => new { t.ItemId, t.Type, t.Quantity })
            .ToListAsync(cancellationToken);

        var balanceByItem = ledgerRows
            .GroupBy(t => t.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity));

        List<Guid> itemIds;

        if (request.ItemIds is { Count: > 0 })
        {
            itemIds = request.ItemIds.Distinct().ToList();

            var existingCount = await dbContext.Items.AsNoTracking().CountAsync(i => itemIds.Contains(i.Id), cancellationToken);

            if (existingCount != itemIds.Count)
                return Result.Failure<Guid>(Error.Validation("CycleCount.InvalidItem", "One or more specified items do not exist."));
        }
        else
        {
            itemIds = balanceByItem.Where(kvp => kvp.Value != 0).Select(kvp => kvp.Key).ToList();

            if (itemIds.Count == 0)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "CycleCount.NoItemsToCount", "The warehouse has no items with a non-zero on-hand balance to count. Specify item ids explicitly instead."));
            }
        }

        var number = await documentNumberGenerator.GenerateAsync("CYCLECOUNT", cancellationToken);

        var cycleCount = CycleCount.Create(
            _ => number,
            request.WarehouseId,
            request.ScheduledDate,
            request.Notes);

        foreach (var itemId in itemIds)
            cycleCount.AddLine(itemId, balanceByItem.GetValueOrDefault(itemId, 0m));

        await unitOfWork.Repository<CycleCount>().AddAsync(cycleCount, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(cycleCount.Id);
    }
}
