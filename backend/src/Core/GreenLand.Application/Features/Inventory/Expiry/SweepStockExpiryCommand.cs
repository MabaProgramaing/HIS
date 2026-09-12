using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Expiry;

/// <summary>
/// Emits <c>ItemExpiringSoon</c> and <c>ItemExpired</c> for lots that have crossed a threshold since
/// the last sweep (spec §18.2, §36, §42).
///
/// Expiry previously existed only as a report somebody had to remember to open. That is the wrong
/// shape for the problem: stock expires whether or not anybody ran the report, and by the time a
/// weekly review notices, the window in which the goods could still have been used, transferred or
/// returned has usually closed.
///
/// Emitted once per lot per threshold. A lot that is 30 days out today raises the 30-day warning
/// today and does not raise it again tomorrow, because a notification that repeats daily is one
/// people learn to ignore.
/// </summary>
public sealed record SweepStockExpiryCommand : ICommand<Result<int>>, ISystemDispatchedRequest;

public sealed class SweepStockExpiryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SweepStockExpiryCommand, Result<int>>
{
    /// <summary>
    /// Warn at 90, 30 and 7 days. Three thresholds rather than one because they call for different
    /// responses: at 90 days stock can still be transferred to a site that will use it, at 30 it can
    /// be prioritised for issue, and at 7 the realistic question is whether it can be returned.
    /// </summary>
    private static readonly int[] WarningThresholds = [90, 30, 7];

    public async Task<Result<int>> Handle(SweepStockExpiryCommand request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var horizon = today.AddDays(WarningThresholds.Max());

        var lots = await dbContext.StockLots
            .Where(l => l.ExpiryDate != null && l.ExpiryDate <= horizon)
            .ToListAsync(cancellationToken);

        if (lots.Count == 0)
            return Result.Success(0);

        var lotIds = lots.Select(l => l.Id).ToList();

        // Only lots with stock still on hand are worth anyone's attention: an expired lot that was
        // fully consumed months ago is not a problem, and raising it would bury the ones that are.
        var heldByLot = (await dbContext.StockBalances.AsNoTracking()
                .Where(b => b.StockLotId != null
                            && lotIds.Contains(b.StockLotId.Value)
                            && b.QuantityOnHand > 0)
                .Select(b => new { b.StockLotId, b.QuantityOnHand })
                .ToListAsync(cancellationToken))
            .GroupBy(b => b.StockLotId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));

        var raised = 0;

        foreach (var lot in lots)
        {
            if (!heldByLot.TryGetValue(lot.Id, out var quantity) || quantity <= 0)
                continue;

            var expiry = lot.ExpiryDate!.Value;
            var daysRemaining = expiry.DayNumber - today.DayNumber;

            if (daysRemaining < 0)
            {
                // Expired exactly once, on the day it happened. Re-raising it every sweep would turn
                // a fact worth acting on into background noise.
                if (daysRemaining == -1)
                {
                    lot.RaiseExpired(quantity);
                    raised++;
                }

                continue;
            }

            // Exactly on a threshold: crossing it is the event, not sitting inside it.
            if (WarningThresholds.Contains(daysRemaining))
            {
                lot.RaiseExpiringSoon(daysRemaining, quantity);
                raised++;
            }
        }

        if (raised > 0)
        {
            foreach (var lot in lots)
                unitOfWork.Repository<StockLot>().Update(lot);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(raised);
    }
}
