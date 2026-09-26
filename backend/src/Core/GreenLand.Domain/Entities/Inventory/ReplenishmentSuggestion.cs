using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>Where a replenishment suggestion has got to (spec §19.3).</summary>
public enum ReplenishmentSuggestionStatus
{
    /// <summary>Computed and waiting for a planner to look at it.</summary>
    Suggested = 1,

    /// <summary>Taken up as-is; a draft requisition was raised from it.</summary>
    Accepted = 2,

    /// <summary>Taken up at a different quantity. The original recommendation is kept alongside.</summary>
    Overridden = 3,

    /// <summary>Judged unnecessary. The reason is kept so the same suggestion is not re-litigated.</summary>
    Dismissed = 4,
}

/// <summary>How the shortfall should be covered (spec §19.1).</summary>
public enum ReplenishmentAction
{
    /// <summary>Buy it in: leads to a suggested purchase requisition.</summary>
    PurchaseRequisition = 1,

    /// <summary>Move it from another warehouse that has spare: a suggested internal transfer.</summary>
    InternalTransfer = 2,
}

/// <summary>
/// A computed recommendation to bring stock back up, together with the arithmetic that produced it
/// (spec §19).
///
/// The stored inputs are the point of this entity, not incidental detail. Spec §19.3 requires that
/// "planning formulas and parameters must be transparent and auditable enough for inventory planners
/// to understand the recommendation" and that "manual overrides preserve the original recommendation
/// and reason". A row that held only an answer would satisfy neither: a planner cannot judge a number
/// whose derivation is gone, and an override that overwrote the original would destroy the very thing
/// somebody would later want to compare against.
///
/// It is also explicitly not a commitment (§19.3). Accepting one raises a *draft* requisition that
/// then follows the normal approval route; the suggestion never bypasses it.
/// </summary>
public sealed class ReplenishmentSuggestion : AuditableEntity
{
    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public ReplenishmentAction Action { get; private set; }

    public ReplenishmentSuggestionStatus Status { get; private set; }

    /// <summary>Where an internal transfer would draw from. Null for a purchase.</summary>
    public Guid? SourceWarehouseId { get; private set; }

    // ---- The recommendation ---------------------------------------------------------------------

    /// <summary>What the calculation says to order. Never changes, even when overridden.</summary>
    public decimal SuggestedQuantity { get; private set; }

    /// <summary>What the planner decided to order instead. Null unless overridden.</summary>
    public decimal? OverriddenQuantity { get; private set; }

    /// <summary>Why the planner departed from the recommendation, or why they dismissed it.</summary>
    public string? OverrideReason { get; private set; }

    /// <summary>The quantity that will actually be requested: the override where there is one.</summary>
    public decimal EffectiveQuantity => OverriddenQuantity ?? SuggestedQuantity;

    // ---- The inputs it was computed from (spec §19.2) ---------------------------------------------

    /// <summary>Available stock at the moment of calculation.</summary>
    public decimal QuantityOnHand { get; private set; }

    /// <summary>The reorder point that was breached.</summary>
    public decimal ReorderPoint { get; private set; }

    /// <summary>Target level the suggestion aims to restore.</summary>
    public decimal ParQuantity { get; private set; }

    public decimal SafetyStock { get; private set; }

    /// <summary>Mean daily consumption over the look-back window, from the ledger.</summary>
    public decimal AverageDailyConsumption { get; private set; }

    /// <summary>Days of history the average was taken over, so the reader can judge how solid it is.</summary>
    public int ConsumptionWindowDays { get; private set; }

    /// <summary>Supplier lead time used. Null when no approved supplier records one.</summary>
    public int? LeadTimeDays { get; private set; }

    /// <summary>Quantity already on order and not yet received — deducted, so the same need is not ordered twice.</summary>
    public decimal OnOrderQuantity { get; private set; }

    /// <summary>Quantity already reserved against this stock, which is therefore not available to meet demand.</summary>
    public decimal ReservedQuantity { get; private set; }

    /// <summary>
    /// Expected consumption across the lead time, the reason a reorder point exists at all: ordering
    /// only when stock hits the point is useless if it runs out before the delivery arrives.
    /// </summary>
    public decimal LeadTimeDemand { get; private set; }

    public Guid? ResultingRequisitionId { get; private set; }

    public DateTimeOffset CalculatedAt { get; private set; }

    private ReplenishmentSuggestion()
    {
    }

    public static ReplenishmentSuggestion Create(
        Guid itemId,
        Guid warehouseId,
        ReplenishmentAction action,
        decimal suggestedQuantity,
        decimal quantityOnHand,
        decimal reorderPoint,
        decimal parQuantity,
        decimal safetyStock,
        decimal averageDailyConsumption,
        int consumptionWindowDays,
        int? leadTimeDays,
        decimal onOrderQuantity,
        decimal reservedQuantity,
        decimal leadTimeDemand,
        Guid? sourceWarehouseId = null)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (suggestedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(suggestedQuantity), "A suggestion must recommend a positive quantity.");

        if (action == ReplenishmentAction.InternalTransfer && sourceWarehouseId is null)
            throw new ArgumentException("An internal transfer needs a source warehouse.", nameof(sourceWarehouseId));

        var suggestion = new ReplenishmentSuggestion
        {
            ItemId = itemId,
            WarehouseId = warehouseId,
            Action = action,
            Status = ReplenishmentSuggestionStatus.Suggested,
            SourceWarehouseId = sourceWarehouseId,
            SuggestedQuantity = suggestedQuantity,
            QuantityOnHand = quantityOnHand,
            ReorderPoint = reorderPoint,
            ParQuantity = parQuantity,
            SafetyStock = safetyStock,
            AverageDailyConsumption = averageDailyConsumption,
            ConsumptionWindowDays = consumptionWindowDays,
            LeadTimeDays = leadTimeDays,
            OnOrderQuantity = onOrderQuantity,
            ReservedQuantity = reservedQuantity,
            LeadTimeDemand = leadTimeDemand,
            CalculatedAt = DateTimeOffset.UtcNow,
        };

        suggestion.AddDomainEvent(new ReplenishmentSuggestedDomainEvent(
            suggestion.Id, itemId, warehouseId, action.ToString(), suggestedQuantity));

        return suggestion;
    }

    /// <summary>
    /// Takes the suggestion up as recommended, recording the draft requisition it produced. Spec
    /// §19.3: this is not a purchase commitment -- the requisition still goes through approval.
    /// </summary>
    public void Accept(Guid requisitionId)
    {
        RequireOpen();

        Status = ReplenishmentSuggestionStatus.Accepted;
        ResultingRequisitionId = requisitionId;
    }

    /// <summary>
    /// Takes it up at a different quantity. The recommendation itself is untouched -- §19.3 requires
    /// an override to preserve the original and the reason, which is the only way anyone can later
    /// tell whether the planner or the formula was right.
    /// </summary>
    public void Override(decimal newQuantity, string reason, Guid requisitionId)
    {
        RequireOpen();

        if (newQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(newQuantity), "An overridden quantity must be positive.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("An override must say why it departs from the recommendation.", nameof(reason));

        Status = ReplenishmentSuggestionStatus.Overridden;
        OverriddenQuantity = newQuantity;
        OverrideReason = reason.Trim();
        ResultingRequisitionId = requisitionId;
    }

    /// <summary>Judges the suggestion unnecessary, with a reason so it is not simply recomputed and re-read.</summary>
    public void Dismiss(string reason)
    {
        RequireOpen();

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A dismissal must say why.", nameof(reason));

        Status = ReplenishmentSuggestionStatus.Dismissed;
        OverrideReason = reason.Trim();
    }

    private void RequireOpen()
    {
        if (Status != ReplenishmentSuggestionStatus.Suggested)
            throw new InvalidOperationException("This suggestion has already been acted on.");
    }
}
