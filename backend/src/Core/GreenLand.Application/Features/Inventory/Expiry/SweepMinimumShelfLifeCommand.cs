using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Expiry;

/// <summary>
/// Emits <c>MinimumShelfLifeViolation</c> for batches that have fallen below the shelf life a picking policy
/// requires (HIS-218).
///
/// <para>
/// <b>The chain existed end to end and the first link was missing.</b> <c>AlertCatalog</c> carries the entry
/// (<i>"Batch below minimum shelf life"</i>, deep link <c>/inventory/expiring-stock</c>),
/// <c>InventoryIntegrationEnvelopes</c> registers the envelope builder, and
/// <c>MinimumShelfLifeViolationToOutboxHandler</c> subscribes and publishes — but nothing raised the domain
/// event, so an administrator could configure an alert rule for something that could not occur, and the rules
/// page offered it.
/// </para>
///
/// <para>
/// <b>And the silence mattered because the refusal already worked.</b> <c>PickLotSuggestionService</c> declines
/// such a batch with <c>LotIneligibilityReason.BelowMinimumShelfLife</c> when policy blocks. So the stock was
/// being quietly refused at pick time while the alert that exists to tell somebody never fired: nobody was
/// prompted to rotate, redistribute or dispose of it, and it sat until it expired.
/// </para>
///
/// <para>
/// <b>Why a sweep and not the pick path — the design question this task had to answer.</b>
/// <c>PickLotSuggestionService</c> is a <b>query</b>: raising from there would fire an alert every time
/// somebody merely looked at candidates, which is the noise <c>AlertCatalog</c> warns against — <i>"an alert
/// stream nobody reads, which is the same as no alerts at all but noisier"</i>. Falling below a minimum is a
/// fact about the batch and the clock rather than about any transaction, which makes
/// <see cref="SweepStockExpiryCommand"/> next door the exact analogue, and it is the sibling that already
/// solved this — down to the idempotence trick below.
/// </para>
///
/// <para>
/// <b>Once per batch, by firing on the CROSSING rather than inside the window.</b> The sibling fires when
/// <c>daysRemaining</c> equals a threshold exactly; here the threshold is the policy's
/// <c>MinimumShelfLifeDays</c>, and the first violating day is <c>required - 1</c>, because the pick-time test
/// is <c>remaining &lt; required</c>. A batch below the minimum today raised the event on the day it crossed
/// and does not raise it again tomorrow.
/// </para>
///
/// <para>
/// <b>A policy requiring one day never fires, deliberately.</b> Its crossing day would be
/// <c>remaining == 0</c>, and a lot with no days left is <i>expired</i> — excluded at pick time before the
/// minimum is consulted, and already reported by the expiry sweep. Alerting here would duplicate that.
/// </para>
/// </summary>
public sealed record SweepMinimumShelfLifeCommand : ICommand<Result<int>>, ISystemDispatchedRequest;

public sealed class SweepMinimumShelfLifeCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SweepMinimumShelfLifeCommand, Result<int>>
{
    public async Task<Result<int>> Handle(SweepMinimumShelfLifeCommand request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        // Only policies that actually set a minimum matter, and the widest one sets the horizon: a policy
        // requiring 180 days crosses at 179, which a fixed 90-day window would never see. The sibling's
        // horizon is its own largest threshold for the same reason.
        var policies = await dbContext.PickingStrategyPolicies.AsNoTracking()
            .Where(p => p.IsActive && p.MinimumShelfLifeDays != null)
            .ToListAsync(cancellationToken);

        if (policies.Count == 0)
            return Result.Success(0);

        var horizon = today.AddDays(policies.Max(p => p.MinimumShelfLifeDays!.Value));

        // Balances rather than lots, because the requirement depends on the WAREHOUSE the stock sits in: the
        // same batch can be inside one site's minimum and outside another's.
        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.StockLotId != null && b.QuantityOnHand > 0)
            .Select(b => new { StockLotId = b.StockLotId!.Value, b.ItemId, b.WarehouseId })
            .Distinct()
            .ToListAsync(cancellationToken);

        if (balances.Count == 0)
            return Result.Success(0);

        var lotIds = balances.Select(b => b.StockLotId).Distinct().ToList();

        var lots = await dbContext.StockLots
            .Where(l => lotIds.Contains(l.Id) && l.ExpiryDate != null && l.ExpiryDate <= horizon)
            .ToListAsync(cancellationToken);

        if (lots.Count == 0)
            return Result.Success(0);

        var lotsById = lots.ToDictionary(l => l.Id);
        var itemIds = balances.Select(b => b.ItemId).Distinct().ToList();

        var categoryByItem = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.CategoryId })
            .ToDictionaryAsync(i => i.Id, i => i.CategoryId, cancellationToken);

        var warehouseIds = balances.Select(b => b.WarehouseId).Distinct().ToList();

        var facilityByWarehouse = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.FacilityId })
            .ToDictionaryAsync(w => w.Id, w => w.FacilityId, cancellationToken);

        var raised = 0;
        var touched = new HashSet<Guid>();

        foreach (var balance in balances)
        {
            if (!lotsById.TryGetValue(balance.StockLotId, out var lot))
                continue;

            if (!categoryByItem.TryGetValue(balance.ItemId, out var categoryId))
                continue;

            var policy = MostSpecific(
                policies, categoryId, balance.WarehouseId, facilityByWarehouse.GetValueOrDefault(balance.WarehouseId));

            if (policy?.MinimumShelfLifeDays is not { } required)
                continue;

            var remaining = lot.ExpiryDate!.Value.DayNumber - today.DayNumber;

            // The crossing, and only the crossing. remaining > 0 keeps an already-expired lot out: that is the
            // expiry sweep's business, and the pick path excludes it before the minimum is consulted.
            if (remaining <= 0 || remaining != required - 1)
                continue;

            lot.RaiseMinimumShelfLifeViolation(
                balance.WarehouseId, remaining, required, policy.BlockBelowMinimumShelfLife);

            raised++;
            touched.Add(lot.Id);
        }

        if (raised > 0)
        {
            foreach (var lotId in touched)
                unitOfWork.Repository<StockLot>().Update(lotsById[lotId]);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(raised);
    }

    /// <summary>
    /// The same resolution <c>PickLotSuggestionService.ResolvePolicyAsync</c> performs, against a list already
    /// in memory: most specific active policy wins, and <c>Specificity</c> is computed on the entity so the
    /// tie-break lives with the rule it belongs to. Reused rather than reinvented — the alert has to agree
    /// with the refusal about which policy applies, or it reports a threshold nobody is enforcing.
    /// </summary>
    private static PickingStrategyPolicy? MostSpecific(
        List<PickingStrategyPolicy> policies, Guid categoryId, Guid warehouseId, Guid? facilityId) =>
        policies
            .Where(p => p.Matches(categoryId, warehouseId, facilityId))
            .OrderByDescending(p => p.Specificity)
            .FirstOrDefault();
}
