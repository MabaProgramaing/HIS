using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// A replenishment need was computed (spec §19.1, §36). Explicitly not a purchase commitment: a
/// consumer should treat it as a planning signal, not as an instruction to buy.
/// </summary>
public sealed class ReplenishmentSuggestedDomainEvent(
    Guid suggestionId, Guid itemId, Guid warehouseId, string action, decimal suggestedQuantity)
    : IDomainEvent
{
    public Guid SuggestionId { get; } = suggestionId;

    public Guid ItemId { get; } = itemId;

    public Guid WarehouseId { get; } = warehouseId;

    /// <summary>PurchaseRequisition or InternalTransfer.</summary>
    public string Action { get; } = action;

    public decimal SuggestedQuantity { get; } = suggestedQuantity;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
