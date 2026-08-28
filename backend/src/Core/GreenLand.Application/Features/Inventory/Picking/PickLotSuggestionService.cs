using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Picking;

/// <summary>Why a batch was refused as a pick candidate (spec §17.1, §18.2).</summary>
public enum LotIneligibilityReason
{
    Expired = 1,
    RecallBlocked = 2,
    BelowMinimumShelfLife = 3,
    NotAvailableStatus = 4,
}

/// <summary>
/// One batch the picker could take, in the order policy says to take them. <see cref="Rank"/> is
/// 1 for the batch that should go first.
/// </summary>
public sealed record SuggestedPickLot(
    int Rank,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    DateTimeOffset ReceivedAt,
    Guid? LocationId,
    decimal AvailableQuantity,
    int? RemainingShelfLifeDays,
    bool BelowMinimumShelfLife);

/// <summary>A batch that exists but must not be proposed, and why.</summary>
public sealed record IneligibleLot(
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    decimal AvailableQuantity,
    LotIneligibilityReason Reason);

public sealed record PickLotSuggestion(
    PickingStrategy Strategy,
    int? MinimumShelfLifeDays,
    bool BlockBelowMinimumShelfLife,
    decimal RequestedQuantity,
    decimal CoveredQuantity,
    IReadOnlyList<SuggestedPickLot> Lots,
    IReadOnlyList<IneligibleLot> Ineligible)
{
    /// <summary>True when the eligible batches together cannot cover what was asked for.</summary>
    public bool IsShort => CoveredQuantity < RequestedQuantity;
}

/// <summary>
/// Decides which batch should leave the shelf (spec §17.1, §18.2). The rules it enforces are the
/// ones that are unsafe to leave to a picker's judgement:
///
/// <list type="bullet">
/// <item>An expired batch is never proposed, whatever the strategy says.</item>
/// <item>A recall-blocked batch is never proposed — that is the entire point of blocking it.</item>
/// <item>Only <see cref="StockStatus.Available"/> stock is a candidate: quarantined, rejected, and
/// in-transit quantities exist but are not the store's to give.</item>
/// <item>A batch below the configured minimum shelf life is excluded when policy blocks, and
/// surfaced with a flag when policy only warns.</item>
/// </list>
///
/// Ineligible batches are returned rather than silently dropped, so a picker facing an empty
/// suggestion can see that the stock exists but is quarantined or short-dated, instead of concluding
/// the shelf is bare.
/// </summary>
public interface IPickLotSuggestionService
{
    Task<PickLotSuggestion> SuggestAsync(
        Guid itemId,
        Guid warehouseId,
        decimal requestedQuantity,
        Guid? facilityId = null,
        int? minimumShelfLifeDaysOverride = null,
        CancellationToken cancellationToken = default);
}

public sealed class PickLotSuggestionService(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IPickLotSuggestionService
{
    public async Task<PickLotSuggestion> SuggestAsync(
        Guid itemId,
        Guid warehouseId,
        decimal requestedQuantity,
        Guid? facilityId = null,
        int? minimumShelfLifeDaysOverride = null,
        CancellationToken cancellationToken = default)
    {
        var policy = await ResolvePolicyAsync(itemId, warehouseId, facilityId, cancellationToken);

        var minimumShelfLifeDays = minimumShelfLifeDaysOverride ?? policy.MinimumShelfLifeDays;
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == itemId && b.WarehouseId == warehouseId && b.QuantityOnHand > 0)
            .Select(b => new { b.StockLotId, b.LocationId, b.StockStatus, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var lotIds = balances.Where(b => b.StockLotId.HasValue).Select(b => b.StockLotId!.Value).Distinct().ToList();

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber, l.ExpiryDate, l.IsRecallBlocked, l.CreatedAt })
            .ToDictionaryAsync(l => l.Id, cancellationToken);

        var eligible = new List<SuggestedPickLot>();
        var ineligible = new List<IneligibleLot>();

        foreach (var balance in balances)
        {
            var lot = balance.StockLotId is { } id ? lots.GetValueOrDefault(id) : null;

            if (balance.StockStatus != StockStatus.Available)
            {
                ineligible.Add(new IneligibleLot(
                    balance.StockLotId, lot?.LotNumber, lot?.ExpiryDate, balance.QuantityOnHand,
                    LotIneligibilityReason.NotAvailableStatus));
                continue;
            }

            if (lot?.IsRecallBlocked == true)
            {
                ineligible.Add(new IneligibleLot(
                    balance.StockLotId, lot.LotNumber, lot.ExpiryDate, balance.QuantityOnHand,
                    LotIneligibilityReason.RecallBlocked));
                continue;
            }

            int? remainingDays = lot?.ExpiryDate is { } expiry ? expiry.DayNumber - today.DayNumber : null;

            // Already expired: excluded regardless of strategy or policy. Nothing legitimises issuing it.
            if (remainingDays is <= 0)
            {
                ineligible.Add(new IneligibleLot(
                    balance.StockLotId, lot?.LotNumber, lot?.ExpiryDate, balance.QuantityOnHand,
                    LotIneligibilityReason.Expired));
                continue;
            }

            var belowMinimum = minimumShelfLifeDays is { } required
                               && remainingDays is { } remaining
                               && remaining < required;

            if (belowMinimum && policy.BlockBelowMinimumShelfLife)
            {
                ineligible.Add(new IneligibleLot(
                    balance.StockLotId, lot?.LotNumber, lot?.ExpiryDate, balance.QuantityOnHand,
                    LotIneligibilityReason.BelowMinimumShelfLife));
                continue;
            }

            eligible.Add(new SuggestedPickLot(
                Rank: 0,
                balance.StockLotId,
                lot?.LotNumber,
                lot?.ExpiryDate,
                lot?.CreatedAt ?? DateTimeOffset.MinValue,
                balance.LocationId,
                balance.QuantityOnHand,
                remainingDays,
                belowMinimum));
        }

        var ordered = Order(eligible, policy.Strategy)
            .Select((lot, index) => lot with { Rank = index + 1 })
            .ToList();

        return new PickLotSuggestion(
            policy.Strategy,
            minimumShelfLifeDays,
            policy.BlockBelowMinimumShelfLife,
            requestedQuantity,
            ordered.Sum(l => l.AvailableQuantity),
            ordered,
            ineligible);
    }

    /// <summary>
    /// FEFO sorts by expiry, FIFO by receipt date. Under SpecificLot the caller names the batch, so
    /// the list is returned in a stable, predictable order rather than an implied recommendation —
    /// oldest first, which at least does not encourage hoarding the back of the shelf.
    /// </summary>
    private static IEnumerable<SuggestedPickLot> Order(List<SuggestedPickLot> lots, PickingStrategy strategy) =>
        strategy switch
        {
            // Undated batches sort last under FEFO: something that never expires has no urgency, and
            // putting it ahead of a dated batch would be actively wrong.
            PickingStrategy.Fefo => lots
                .OrderBy(l => l.ExpiryDate is null ? 1 : 0)
                .ThenBy(l => l.ExpiryDate)
                .ThenBy(l => l.ReceivedAt),
            _ => lots.OrderBy(l => l.ReceivedAt).ThenBy(l => l.ExpiryDate),
        };

    /// <summary>
    /// Finds the most specific active policy covering this item and warehouse, falling back to the
    /// FEFO default when none is configured (spec §17.1).
    /// </summary>
    private async Task<PickingStrategyPolicy> ResolvePolicyAsync(
        Guid itemId, Guid warehouseId, Guid? facilityId, CancellationToken cancellationToken)
    {
        var categoryId = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == itemId)
            .Select(i => (Guid?)i.CategoryId)
            .FirstOrDefaultAsync(cancellationToken);

        if (categoryId is not { } category)
            return PickingStrategyPolicy.Default();

        var candidates = await dbContext.PickingStrategyPolicies.AsNoTracking()
            .Where(p => p.IsActive
                        && (p.ItemCategoryId == null || p.ItemCategoryId == category)
                        && (p.WarehouseId == null || p.WarehouseId == warehouseId))
            .ToListAsync(cancellationToken);

        // Specificity is computed on the entity, so the tie-break lives with the rule it belongs to.
        return candidates
            .Where(p => p.Matches(category, warehouseId, facilityId))
            .OrderByDescending(p => p.Specificity)
            .FirstOrDefault()
            ?? PickingStrategyPolicy.Default();
    }
}
