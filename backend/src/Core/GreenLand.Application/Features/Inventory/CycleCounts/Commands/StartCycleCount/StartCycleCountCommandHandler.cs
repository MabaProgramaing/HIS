using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.StartCycleCount;

/// <summary>
/// Same materialize-then-aggregate ledger pattern as CreateCycleCountCommandHandler when
/// ResnapshotExpectedQuantities is requested -- Npgsql cannot translate the
/// InventoryTransaction.IsInbound(...) conditional inside a GroupBy/Sum.
/// </summary>
public sealed class StartCycleCountCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<StartCycleCountCommand, Result>
{
    public async Task<Result> Handle(StartCycleCountCommand request, CancellationToken cancellationToken)
    {
        var cycleCount = await dbContext.CycleCounts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (cycleCount is null)
            return Result.Failure(Error.NotFound("CycleCount.NotFound", $"Cycle count '{request.Id}' was not found."));

        Func<Guid, decimal>? expectedQuantityLookup = null;

        if (request.ResnapshotExpectedQuantities)
        {
            var itemIds = cycleCount.Lines.Select(l => l.ItemId).ToList();

            var ledgerRows = await dbContext.InventoryTransactions.AsNoTracking()
                .Where(t => t.WarehouseId == cycleCount.WarehouseId && itemIds.Contains(t.ItemId))
                .Select(t => new { t.ItemId, t.Type, t.Quantity })
                .ToListAsync(cancellationToken);

            var balanceByItem = ledgerRows
                .GroupBy(t => t.ItemId)
                .ToDictionary(g => g.Key, g => g.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity));

            expectedQuantityLookup = itemId => balanceByItem.GetValueOrDefault(itemId, 0m);
        }

        try
        {
            cycleCount.Start(request.ResnapshotExpectedQuantities, expectedQuantityLookup);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CycleCount.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<CycleCount>().Update(cycleCount);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
